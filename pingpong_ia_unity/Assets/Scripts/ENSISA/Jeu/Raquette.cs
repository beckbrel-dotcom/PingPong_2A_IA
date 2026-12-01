using UnityEngine;

namespace PingPongIA
{
    /// <summary>
    /// Une raquette. Elle se déplace dans les trois directions, à vitesse
    /// limitée, vers la position <see cref="Cible"/> que lui donne son
    /// pilote (une IA ou un joueur).
    /// </summary>
    public class Raquette : MonoBehaviour
    {
        /// <summary>0 = joueur de gauche, 1 = joueur de droite.</summary>
        public int cote;
        public float vitesseMax = 3f;
        public float acceleration = 30f;
        public Color couleur = Color.white;

        /// <summary>Demi-longueur du manche (m).</summary>
        public const float DEMI_MANCHE = 0.05f;

        public IPiloteRaquette Pilote { get; set; }
        public Vector3 Cible { get; set; }
        public Vector3 Vitesse { get; private set; }

        public Vector3 PositionRepos
        {
            get
            {
                return new Vector3(ConfigJeu.Signe(cote) * ConfigJeu.X_RAQUETTE,
                                   ConfigJeu.Y_RAQUETTE_REPOS, 0f);
            }
        }

        /// <summary>La partie visible (palette et manche), que le personnage prend en main.</summary>
        public Transform Visuel { get { return _visuel; } }
        /// <summary>Vrai quand un personnage tient la raquette : c'est lui qui place le visuel.</summary>
        public bool tenue;
        /// <summary>Élan de la frappe : 1 au moment du coup, puis retombe à 0.</summary>
        public float Elan { get { return _elan; } }

        // --- Réglages posés par le pilote (joueur humain) -----------------------
        /// <summary>Distance balle-raquette en dessous de laquelle il y a frappe.</summary>
        public float portee = ConfigJeu.PORTEE_RAQUETTE;
        /// <summary>Vrai si la balle n'est frappée que lorsque le joueur appuie sur la touche de frappe.</summary>
        public bool frappeManuelle;
        /// <summary>Vrai si le service attend que le joueur appuie.</summary>
        public bool serviceManuel;
        /// <summary>Le joueur vient de demander le service.</summary>
        public bool serviceDemande;
        private float _fenetreFrappe;

        /// <summary>Vrai si la raquette peut frapper la balle maintenant.</summary>
        public bool PretAFrapper { get { return !frappeManuelle || _fenetreFrappe > 0f; } }

        /// <summary>Le joueur donne un coup de raquette : il vaut pendant <paramref name="duree"/> secondes.</summary>
        public void Armer(float duree)
        {
            _fenetreFrappe = duree;
            _elan = 1f;
        }

        private Transform _visuel;
        private float _elan;
        private Material _matPalette, _matAnneau;
        private Light _lumiere;

        private void Awake()
        {
            Cible = transform.position;
        }

        /// <summary>Construit la raquette : palette, manche et anneau lumineux.</summary>
        public void ConstruireVisuel(Color teinte)
        {
            couleur = teinte;
            float s = ConfigJeu.Signe(cote);

            GameObject racine = new GameObject("Visuel");
            racine.transform.SetParent(transform, false);
            _visuel = racine.transform;

            float d = ConfigJeu.RAYON_RAQUETTE * 2f;

            GameObject palette = Primitive(PrimitiveType.Cylinder, "Palette", _visuel);
            palette.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            palette.transform.localScale = new Vector3(d, 0.006f, d);
            _matPalette = FabriqueMateriau.Creer(Color.Lerp(teinte, Color.black, 0.35f), 0f, 0.35f);
            palette.GetComponent<MeshRenderer>().sharedMaterial = _matPalette;

            GameObject anneau = Primitive(PrimitiveType.Cylinder, "Anneau", _visuel);
            anneau.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            anneau.transform.localScale = new Vector3(d * 1.10f, 0.003f, d * 1.10f);
            _matAnneau = FabriqueMateriau.CreerLueur(teinte, 2.6f);
            anneau.GetComponent<MeshRenderer>().sharedMaterial = _matAnneau;

            GameObject manche = Primitive(PrimitiveType.Cube, "Manche", _visuel);
            manche.transform.localPosition = new Vector3(0f, -ConfigJeu.RAYON_RAQUETTE - DEMI_MANCHE + 0.005f, 0f);
            manche.transform.localScale = new Vector3(0.022f, DEMI_MANCHE * 2f, 0.030f);
            manche.GetComponent<MeshRenderer>().sharedMaterial =
                FabriqueMateriau.Creer(new Color(0.85f, 0.75f, 0.6f), 0f, 0.3f);

            // Une petite lumière colorée accompagne la raquette.
            GameObject goLumiere = new GameObject("Lumiere");
            goLumiere.transform.SetParent(transform, false);
            goLumiere.transform.localPosition = new Vector3(-s * 0.15f, 0.05f, 0f);
            Light lumiere = goLumiere.AddComponent<Light>();
            lumiere.type = LightType.Point;
            lumiere.color = teinte;
            lumiere.range = 0.8f;
            lumiere.intensity = 0.22f;
            lumiere.shadows = LightShadows.None;
            _lumiere = lumiere;
        }

        /// <summary>Change la couleur de la raquette (choisie sur l'écran de sélection).</summary>
        public void Colorer(Color teinte)
        {
            couleur = teinte;
            if (_matPalette != null) _matPalette.SetColor("_BaseColor", Color.Lerp(teinte, Color.black, 0.35f));
            if (_matAnneau != null) FabriqueMateriau.RegleLueur(_matAnneau, teinte, 2.6f);
            if (_lumiere != null) _lumiere.color = teinte;
        }

        private static GameObject Primitive(PrimitiveType type, string nom, Transform parent)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = nom;
            Collider c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);
            go.transform.SetParent(parent, false);
            return go;
        }

        /// <summary>Replace la raquette à sa position de repos.</summary>
        public void Replacer()
        {
            transform.position = PositionRepos;
            Cible = PositionRepos;
            Vitesse = Vector3.zero;
        }

        /// <summary>Appelé par la balle au moment de la frappe (animation).</summary>
        public void SignalerFrappe(Vector3 vitesseBalle)
        {
            _elan = 1f;
            _fenetreFrappe = 0f;
        }

        /// <summary>
        /// Le déplacement suit le pas fixe de la physique (comme la balle et
        /// comme l'entraînement de l'IA) : il ne dépend donc pas du nombre
        /// d'images par seconde, et la frappe voit la raquette au bon endroit
        /// à chaque pas de la balle.
        /// </summary>
        private void FixedUpdate()
        {
            float h = Time.fixedDeltaTime;
            if (h <= 0f) return;

            float s = ConfigJeu.Signe(cote);
            Vector3 cible = Cible;
            cible.x = s * Mathf.Clamp(cible.x * s, ConfigJeu.X_RAQUETTE_MIN, ConfigJeu.X_RAQUETTE_MAX);
            cible.y = Mathf.Clamp(cible.y, ConfigJeu.Y_RAQUETTE_MIN, ConfigJeu.Y_RAQUETTE_MAX);
            cible.z = Mathf.Clamp(cible.z, -ConfigJeu.Z_RAQUETTE_MAX, ConfigJeu.Z_RAQUETTE_MAX);

            // La raquette accélère vers sa cible, puis freine en arrivant.
            Vector3 voulue = Vector3.ClampMagnitude((cible - transform.position) * 14f, vitesseMax);
            Vitesse = Vector3.MoveTowards(Vitesse, voulue, acceleration * h);
            transform.position += Vitesse * h;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            float s = ConfigJeu.Signe(cote);

            _elan = Mathf.MoveTowards(_elan, 0f, dt * 5f);
            _fenetreFrappe = Mathf.MoveTowards(_fenetreFrappe, 0f, Time.unscaledDeltaTime);
            if (_visuel != null && !tenue)
            {
                // Sans personnage, la raquette s'incline quand elle se déplace, et pivote à la frappe.
                float inclinaison = Mathf.Clamp(-Vitesse.z * 9f, -35f, 35f);
                float coup = Mathf.Sin(_elan * Mathf.PI) * 55f * -s;
                Quaternion voulu = Quaternion.Euler(inclinaison, coup, -s * 12f);
                _visuel.localRotation = Quaternion.Slerp(_visuel.localRotation, voulu, dt * 18f);
            }
        }
    }
}
