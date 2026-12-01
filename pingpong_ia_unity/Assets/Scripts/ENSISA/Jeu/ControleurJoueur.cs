using UnityEngine;

namespace PingPongIA
{
    /// <summary>Un coup du joueur humain : où viser, à quelle vitesse, avec quel effet.</summary>
    public struct Coup
    {
        /// <summary>Profondeur visée dans le camp adverse (0 = près du filet, 1 = fond de table).</summary>
        public float profondeur;
        /// <summary>Position visée sur la largeur de la table, en mètres.</summary>
        public float z;
        /// <summary>Vitesse horizontale de la balle, en m/s.</summary>
        public float vitesse;
        /// <summary>Effet lifté, en rad/s.</summary>
        public float lift;
        /// <summary>Effet latéral, en rad/s.</summary>
        public float effetCote;
    }

    /// <summary>
    /// Pilote une raquette au clavier, à la souris ou à la manette (voir
    /// <see cref="Entrees"/>). Le joueur a la main sur tout :
    ///   - il déplace sa raquette dans les deux directions (les touches
    ///     suivent ce qu'on voit à l'écran, quelle que soit la caméra) ;
    ///   - il sert quand il le décide (touche de frappe) ;
    ///   - il frappe en appuyant sur la touche de frappe, ou de smash, au
    ///     moment où la balle arrive ; la direction tenue à cet instant
    ///     oriente le coup.
    /// Seule la hauteur de la raquette suit la balle automatiquement.
    /// </summary>
    public class ControleurJoueur : MonoBehaviour, IPiloteRaquette
    {
        public enum Commandes
        {
            Solo,      // flèches ou ZQSD, souris, Espace, toutes les manettes
            Gauche,    // ZQSD, Espace, Maj gauche, manette 1
            Droite     // flèches, Entrée, Maj droite, manette 2
        }

        /// <summary>Vitesse de déplacement de la raquette (m/s) et accélération (m/s²).</summary>
        private const float VITESSE = 5.5f;
        private const float ACCELERATION = 45f;
        /// <summary>Durée pendant laquelle un appui « frappe » reste valable (s).</summary>
        private const float FENETRE_FRAPPE = 0.60f, FENETRE_FACILE = 0.90f;
        /// <summary>Distance maximale entre la balle et le centre de la raquette pour la toucher (m).</summary>
        private const float PORTEE = 0.40f, PORTEE_FACILE = 0.50f;

        /// <summary>Essai automatique (option -essaifrappe) : la raquette se place seule, on ne teste que la touche de frappe.</summary>
        public static bool essaiPlacement;

        /// <summary>
        /// Essai automatique (option -essaihumain) : un joueur humain simulé,
        /// avec ses défauts (réaction 0,25 s, erreur de jugement, vitesse du
        /// clavier, frappe imprécise de ±0,12 s). Sert à mesurer la part des
        /// balles qu'un humain arrive à renvoyer.
        /// </summary>
        public static bool essaiHumain;
        private static int _essaiBalles, _essaiRenvois;
        private System.Random _essaiAlea = new System.Random(12);
        private float _essaiChrono, _essaiZ, _essaiX, _essaiMoment;
        private bool _essaiSuivi, _essaiArme;
        private float _essaiDmin = 9f, _essaiDy, _essaiDz, _essaiDx;
        private float _essaiImpact = -1f;   // instant prévu de l'impact (Time.time)
        private bool _essaiPret;
        private int _essaiRenvoisAvant;

        public Raquette raquette;
        public PhysiqueBalle balle;
        public GestionnaireMatch arbitre;
        public Commandes commandes = Commandes.Solo;

        private Vector3 _position;     // x et z voulus de la raquette
        private Vector3 _vitesse;
        private Vector3 _visee;        // direction tenue, dans le repère du terrain
        private bool _smash;
        private bool _souris;
        private Vector3 _positionSouris;
        private Camera _camera;
        private Transform _cible, _ombreCible;   // repères de l'aide : où mettre la raquette
        // Dernière prédiction valable. Après le rebond dans notre camp, le
        // simulateur ne trouve plus de point d'interception (il attend un
        // rebond qui a déjà eu lieu) : on garde alors la dernière, sinon la
        // raquette perdait sa hauteur et l'aide juste avant la frappe.
        private Vector3 _dernierPoint;
        private float _dernierInstant = -1f, _dernierTemps;
        private Material _matCible, _matOmbre;

        public int Profil
        {
            get
            {
                return commandes == Commandes.Gauche ? Entrees.JOUEUR_1
                     : commandes == Commandes.Droite ? Entrees.JOUEUR_2 : Entrees.SOLO;
            }
        }

        private void OnEnable()
        {
            _positionSouris = Input.mousePosition;
            _souris = false;
            _vitesse = Vector3.zero;
            if (raquette != null) _position = raquette.transform.position;
        }

        private void OnDisable()
        {
            MontrerCible(false, Vector3.zero, 0f);
            if (raquette == null) return;
            raquette.frappeManuelle = false;
            raquette.serviceManuel = false;
            raquette.portee = ConfigJeu.PORTEE_RAQUETTE;
        }

        /// <summary>Convertit la direction de l'écran en direction sur le terrain.</summary>
        private Vector3 DirectionTerrain(Vector2 d)
        {
            if (_camera == null) _camera = Camera.main;
            if (_camera == null) return new Vector3(d.y, 0f, -d.x);

            Vector3 droite = _camera.transform.right;
            droite.y = 0f;
            Vector3 avant = _camera.transform.forward;
            avant.y = 0f;
            if (avant.sqrMagnitude < 0.05f)
            {
                // Caméra à la verticale : le haut de l'écran sert d'« avant ».
                avant = _camera.transform.up;
                avant.y = 0f;
            }
            return droite.normalized * d.x + avant.normalized * d.y;
        }

        private void Update()
        {
            if (raquette == null || balle == null || arbitre == null) return;
            if (Time.timeScale <= 0f) return;   // pause

            int profil = Profil;
            float s = ConfigJeu.Signe(raquette.cote);
            float dt = Time.unscaledDeltaTime;

            raquette.vitesseMax = 9f;
            bool aide = ReglagesPartie.aideJoueur;
            raquette.acceleration = aide ? 90f : 30f;   // avec l'aide, la raquette répond tout de suite
            raquette.frappeManuelle = !ReglagesPartie.frappeAuto;
            raquette.serviceManuel = true;
            // Plus la difficulté est basse, plus la raquette touche loin et répond vite.
            // Le joueur la déplace toujours lui-même : le jeu ne joue jamais à sa place.
            raquette.portee = ReglagesPartie.Facile ? PORTEE_FACILE : aide ? PORTEE : 0.34f;
            if (aide) raquette.vitesseMax = ReglagesPartie.Facile ? 12f : 9f;

            // --- Déplacement : accélération franche, arrêt net -----------------
            Vector2 d = Entrees.Direction(profil);
            _visee = DirectionTerrain(d);
            if (essaiHumain) _visee = EssaiDirection(dt, s);
            if (d.sqrMagnitude > 0.01f) _souris = false;
            _vitesse = Vector3.MoveTowards(_vitesse, _visee * (ReglagesPartie.aideJoueur ? VITESSE : 4.4f), ACCELERATION * dt);
            _position += _vitesse * dt;

            if (commandes == Commandes.Solo && d.sqrMagnitude <= 0.01f)
            {
                // La souris place la raquette sur la largeur de la table.
                if ((Input.mousePosition - _positionSouris).sqrMagnitude > 9f) _souris = true;
                if (_souris && Screen.width > 0)
                {
                    float f = Mathf.Clamp01(Input.mousePosition.x / Screen.width);
                    if (raquette.cote == 1) f = 1f - f;
                    float z = Mathf.Lerp(ConfigJeu.Z_RAQUETTE_MAX, -ConfigJeu.Z_RAQUETTE_MAX, f);
                    _position.z = Mathf.Lerp(_position.z, z, 1f - Mathf.Exp(-dt * 22f));
                }
            }
            _positionSouris = Input.mousePosition;

            // Au service, le serveur reste derrière sa ligne de fond.
            bool auService = arbitre.etat == EtatMatch.AttenteService && arbitre.serveur == raquette.cote;
            float xMin = auService ? ConfigJeu.DEMI_LONGUEUR + 0.12f : ConfigJeu.X_RAQUETTE_MIN;
            _position.x = s * Mathf.Clamp(_position.x * s, xMin, ConfigJeu.X_RAQUETTE_MAX);
            _position.z = Mathf.Clamp(_position.z, -ConfigJeu.Z_RAQUETTE_MAX, ConfigJeu.Z_RAQUETTE_MAX);

            // --- Hauteur : elle suit la balle qui arrive -------------------------
            Vector3 cible = _position;
            cible.y = ConfigJeu.Y_RAQUETTE_REPOS;
            bool pourMoi = arbitre.etat == EtatMatch.EnCours && !balle.Tenue &&
                           arbitre.DernierFrappeur != raquette.cote;
            bool vue = false;
            Vector3 point = Vector3.zero;
            float temps = 0f;
            if (pourMoi && SimulateurBalle.PredireInterception(balle.Etat, raquette.cote, Mathf.Abs(_position.x),
                                                               out point, out temps))
            {
                vue = true;
                _dernierPoint = point;
                _dernierTemps = temps;
                _dernierInstant = Time.time;
            }
            else if (pourMoi && _dernierInstant >= 0f && Time.time - _dernierInstant < _dernierTemps + 0.15f)
            {
                vue = true;
                point = _dernierPoint;
                temps = Mathf.Max(0f, _dernierTemps - (Time.time - _dernierInstant));
            }
            if (!pourMoi) _dernierInstant = -1f;
            if (vue)
            {
                cible.y = point.y;
                // Le joueur place lui-même sa raquette, à toutes les difficultés :
                // l'aide (Facile, Normal) montre seulement où aller (l'anneau).
                if (essaiPlacement) { _position.z = point.z; cible.z = point.z; }
            }
            raquette.Cible = cible;
            MontrerCible(vue && ReglagesPartie.aideJoueur, point, temps);

            // --- Frappe et service ----------------------------------------------
            bool frappe = Entrees.Frappe(profil);
            bool smash = Entrees.Smash(profil);
            if (essaiHumain) frappe = EssaiFrappe(auService, vue, temps);
            if (frappe || smash)
            {
                if (auService)
                {
                    raquette.serviceDemande = true;
                }
                else
                {
                    _smash = smash;
                    // Appui un peu tardif, balle encore à portée de bras : on frappe quand même.
                    if (!(aide && balle.FrappeTardive(raquette, ReglagesPartie.Facile ? 0.60f : 0.45f)))
                        raquette.Armer(aide ? (ReglagesPartie.Facile ? FENETRE_FACILE : FENETRE_FRAPPE) : 0.42f);
                }
            }
        }

        private float Gauss()
        {
            double u = 1.0 - _essaiAlea.NextDouble(), v = _essaiAlea.NextDouble();
            return (float)(System.Math.Sqrt(-2.0 * System.Math.Log(u)) * System.Math.Cos(2.0 * System.Math.PI * v));
        }

        /// <summary>Le joueur simulé va vers l'endroit où il croit que la balle arrive.</summary>
        private Vector3 EssaiDirection(float dt, float s)
        {
            bool pourMoi = arbitre.etat == EtatMatch.EnCours && !balle.Tenue && arbitre.DernierFrappeur != raquette.cote;
            if (!pourMoi)
            {
                if (_essaiSuivi && raquette != null)
                {
                    _essaiSuivi = false;
                    Debug.Log("ESSAI_BALLE renvoyee=" + (_essaiRenvois > _essaiRenvoisAvant) +
                              " dmin=" + _essaiDmin.ToString("F2") + " dx=" + _essaiDx.ToString("F2") +
                              " dy=" + _essaiDy.ToString("F2") + " dz=" + _essaiDz.ToString("F2") +
                              " arme=" + _essaiPret + " appui=" + _essaiArme + " moment=" + _essaiMoment.ToString("F2"));
                }
                _essaiChrono = 0f;
                return Vector3.zero;
            }
            // Mesure : au plus près, où était la balle par rapport à la raquette ?
            Vector3 ecart = balle.Position - raquette.transform.position;
            if (ecart.magnitude < _essaiDmin)
            {
                _essaiDmin = ecart.magnitude;
                _essaiDx = ecart.x; _essaiDy = ecart.y; _essaiDz = ecart.z;
                _essaiPret = raquette.PretAFrapper;
            }
            if (!_essaiSuivi)
            {
                _essaiSuivi = true;
                _essaiArme = false;
                _essaiDmin = 9f;
                _essaiImpact = -1f;
                _essaiRenvoisAvant = _essaiRenvois;
                _essaiBalles++;
                _essaiMoment = 0.12f + Gauss() * 0.12f;   // instant de frappe visé (avant l'impact)
            }
            _essaiChrono += dt;
            if (_essaiChrono < 0.25f) return Vector3.zero;   // temps de réaction

            // Il réévalue sa cible 4 fois par seconde, avec une erreur de jugement.
            Vector3 point; float temps;
            if (Mathf.Repeat(_essaiChrono, 0.25f) < dt &&
                SimulateurBalle.PredireInterception(balle.Etat, raquette.cote, Mathf.Abs(_position.x), out point, out temps))
            {
                _essaiZ = point.z + Gauss() * 0.15f;
                _essaiX = point.x + Gauss() * 0.20f;
            }
            Vector3 dir = Vector3.zero;
            if (Mathf.Abs(_essaiZ - _position.z) > 0.04f) dir.z = Mathf.Sign(_essaiZ - _position.z);
            if (!ReglagesPartie.aideJoueur && Mathf.Abs(_essaiX - _position.x) > 0.06f) dir.x = Mathf.Sign(_essaiX - _position.x);
            return dir.normalized;
        }

        /// <summary>Le joueur simulé appuie sur « frappe » un peu avant ou après le bon moment.</summary>
        private bool EssaiFrappe(bool auService, bool vue, float temps)
        {
            if (auService) return Random.value < 0.02f;
            if (!_essaiSuivi || _essaiArme || _essaiChrono < 0.25f) return false;
            // Instant prévu de l'impact (gardé même quand la balle a passé la raquette).
            if (vue && temps > 0.02f) _essaiImpact = Time.time + temps;
            if (_essaiImpact < 0f) return false;
            // Il appuie à « impact - moment » : avant si moment > 0, après s'il est en retard.
            if (Time.time >= _essaiImpact - _essaiMoment)
            {
                _essaiArme = true;
                return true;
            }
            return false;
        }

        /// <summary>Compte les renvois réussis du joueur simulé.</summary>
        public static void EssaiCompterRenvoi() { if (essaiHumain) _essaiRenvois++; }

        public static string EssaiBilan()
        {
            return "ESSAI_HUMAIN difficulte=" + ReglagesPartie.difficulte + " balles=" + _essaiBalles + " renvois=" + _essaiRenvois +
                   " taux=" + (_essaiBalles > 0 ? (100f * _essaiRenvois / _essaiBalles).ToString("F0") : "-") + "%";
        }

        /// <summary>
        /// Repère de l'aide : un anneau lumineux à l'endroit où la raquette
        /// doit être quand la balle arrive, et son ombre au sol. Il devient
        /// plus net à l'approche de la balle, et vert quand la raquette est
        /// bien placée.
        /// </summary>
        private void MontrerCible(bool visible, Vector3 point, float temps)
        {
            if (!visible)
            {
                if (_cible != null) _cible.gameObject.SetActive(false);
                if (_ombreCible != null) _ombreCible.gameObject.SetActive(false);
                return;
            }
            if (_cible == null)
            {
                _cible = Quad("CibleJoueur", out _matCible);
                _ombreCible = Quad("OmbreCibleJoueur", out _matOmbre);
            }
            _cible.gameObject.SetActive(true);
            _ombreCible.gameObject.SetActive(true);

            float distance = raquette != null ? Vector2.Distance(new Vector2(raquette.transform.position.x, raquette.transform.position.z),
                                                                 new Vector2(point.x, point.z)) : 1f;
            bool place = distance < PORTEE * 0.6f;
            // Repère de rythme : l'anneau se resserre à l'approche de la balle ;
            // il devient vert quand c'est le moment d'appuyer (raquette bien placée).
            bool moment = temps < 0.45f;
            Color c = place && moment ? new Color(0.3f, 1f, 0.45f)
                    : place ? Color.Lerp(new Color(0.3f, 1f, 0.45f), raquette.couleur, 0.5f)
                    : Color.Lerp(raquette.couleur, Color.white, 0.35f);
            float nettete = Mathf.Lerp(0.35f, 1f, 1f - Mathf.Clamp01(temps / 1.0f));
            _matCible.SetColor("_BaseColor", c * (2.8f * nettete));
            _matOmbre.SetColor("_BaseColor", c * (1.4f * nettete));

            if (_camera == null) _camera = Camera.main;
            _cible.position = point;
            if (_camera != null) _cible.rotation = Quaternion.LookRotation(point - _camera.transform.position);
            _cible.localScale = Vector3.one * (ConfigJeu.RAYON_RAQUETTE * 2.6f * (1f + 1.5f * Mathf.Clamp01(temps / 0.9f)));
            _ombreCible.position = new Vector3(point.x, 0.015f, point.z);
            _ombreCible.rotation = Quaternion.Euler(90f, 0f, 0f);
            _ombreCible.localScale = Vector3.one * 0.40f;
        }

        private static Transform Quad(string nom, out Material m)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = nom;
            Destroy(go.GetComponent<Collider>());
            m = FabriqueMateriau.CreerAdditif(true);
            MeshRenderer r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }

        public void CalculerFrappe(EtatBalle etat, out Vector3 v, out Vector3 w)
        {
            // La direction tenue oriente le coup ; une balle prise sur le bord
            // de la raquette part un peu de ce côté.
            float ecart = etat.p.z - raquette.transform.position.z;
            float s = ConfigJeu.Signe(raquette.cote);
            bool smash = _smash && raquette.frappeManuelle;
            // Vers le filet : coup plus long ; vers soi : coup plus court.
            float pousse = Mathf.Clamp(-_visee.x * s, -1f, 1f);

            Coup coup = new Coup();
            coup.z = Mathf.Clamp(_visee.z * 0.55f + ecart * 2.2f, -0.62f, 0.62f);
            coup.profondeur = (smash ? 0.78f : 0.64f) + pousse * 0.14f;
            coup.vitesse = (smash ? 12.5f : 8f) + pousse * 1.2f;
            coup.lift = smash ? 80f : 130f;
            // Imprécision du coup : elle grandit avec la difficulté et quand la
            // balle est prise loin du centre de la raquette (on peut faire faute).
            float dispersion = (smash ? 0.07f : 0.03f) + Mathf.Abs(ecart) * 0.25f;
            if (ReglagesPartie.Facile)
            {
                // Facile : la balle du joueur reste plus souvent dans la table.
                coup.z = Mathf.Clamp(_visee.z * 0.5f, -0.5f, 0.5f);
                coup.profondeur = Mathf.Clamp(coup.profondeur, 0.5f, 0.72f);
                dispersion *= 0.8f;
            }
            else dispersion *= ReglagesPartie.aideJoueur ? 2.2f : 2.6f;
            _smash = false;
            EssaiCompterRenvoi();

            Tirer(etat.p, raquette.cote, coup, dispersion, out v, out w);
        }

        public void CalculerService(Vector3 depart, out Vector3 v, out Vector3 w)
        {
            Coup coup = new Coup();
            coup.z = Mathf.Clamp(_visee.z * 0.5f - depart.z * 0.3f, -0.5f, 0.5f);
            coup.profondeur = 0.75f;
            coup.lift = 60f;
            Servir(depart, raquette.cote, coup, 0.03f, out v, out w);
        }
            // ------------------------------------------------------------------
        // Visée assistée du joueur humain : il choisit une direction, le jeu
        // calcule la vitesse qui envoie la balle au point visé. (L'IA Libre,
        // elle, n'a pas cette aide : elle donne directement une vitesse.)
        // ------------------------------------------------------------------

        /// <summary>Point de la table visé par un coup.</summary>
        public static Vector3 PointVise(int cote, Coup c)
        {
            float s = ConfigJeu.Signe(cote);
            float x = -s * Mathf.Lerp(0.25f, ConfigJeu.DEMI_LONGUEUR - 0.06f, Mathf.Clamp01(c.profondeur));
            return new Vector3(x, ConfigJeu.HAUTEUR_TABLE, c.z);
        }

        /// <summary>Transforme un coup en vitesse de balle ; <paramref name="sigma"/> est l'imprécision.</summary>
        public static void Tirer(Vector3 depart, int cote, Coup coup, float sigma, out Vector3 v, out Vector3 w)
        {
            Vector3 cible = PointVise(cote, coup);
            cible.z += ConfigJeu.Gauss() * sigma;
            cible.x += ConfigJeu.Gauss() * sigma * 1.3f;

            float vitesse = Mathf.Max(coup.vitesse, 3f);
            ResultatTir tir = new ResultatTir();
            for (int essai = 0; essai < 6; essai++)
            {
                tir = SimulateurBalle.ResoudreTir(depart, cible, vitesse, coup.lift, coup.effetCote, SimulateurBalle.DT);
                if (tir.valide) break;
                vitesse *= 0.86f;   // trop tendu pour passer le filet : on lève la balle
            }
            v = tir.v;
            w = tir.w;
            if (v.sqrMagnitude < 1f)
            {
                Vector3 d = cible - depart;
                d.y = 0f;
                v = d.normalized * 6f + Vector3.up * 2f;
            }
            v.y += ConfigJeu.Gauss() * sigma * 2.0f;
        }

        public static void Servir(Vector3 depart, int cote, Coup coup, float sigma, out Vector3 v, out Vector3 w)
        {
            float z = Mathf.Clamp(coup.z + ConfigJeu.Gauss() * sigma, -0.6f, 0.6f);
            if (SimulateurBalle.ResoudreService(depart, cote, z, coup.profondeur, coup.lift, out v, out w)) return;
            if (!SimulateurBalle.ResoudreService(depart, cote, 0f, 0.6f, 0f, out v, out w))
            {
                v = new Vector3(-ConfigJeu.Signe(cote) * 4.5f, -0.8f, -depart.z);
                w = Vector3.zero;
            }
        }
    }
}
