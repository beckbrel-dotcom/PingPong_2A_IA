using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PingPongIA
{
    /// <summary>
    /// Tous les effets spéciaux, générés par le code (aucun prefab, aucune
    /// texture importée, aucun fichier son) :
    ///   - traînée lumineuse et halo de la balle ;
    ///   - étincelles à la frappe, onde de choc sur la table ;
    ///   - smash : onde de choc, arrêt sur image, tremblement, zoom ;
    ///   - point : ralenti, confettis, néons qui s'embrasent, public debout ;
    ///   - sons synthétisés (raquette, table, filet, smash, public).
    /// </summary>
    public class EffetsSecondaires : MonoBehaviour
    {
        public PhysiqueBalle balle;
        public GestionnaireMatch match;
        public ConstructeurScene decor;

        /// <summary>Un smash vient d'être frappé (côté du joueur).</summary>
        public System.Action<int> SurSmash;

        private TrailRenderer _trainee;
        private Light _halo;
        private ParticleSystem _etincelles;
        private ParticleSystem _ondes;
        private ParticleSystem _chocs;
        private ParticleSystem _confettis;
        private LecteurSons _audio;
        private AudioClip _sonRaquette, _sonTable, _sonSol, _sonFilet, _sonSmash, _sonPublic,
                          _sonPublicFin, _sonApplaudissements, _sonObstacle;

        private float _ralenti;        // durée restante du ralenti (temps réel)
        private float _facteurRalenti = 1f;
        private ChromaticAberration _aberration;
        private float _aberrationForce;

        private void Start()
        {
            ConstruireBalle();
            _etincelles = Particules("Etincelles", false, 0.35f, 0.022f, 2.6f, 1.2f, false);
            _ondes = Particules("Ondes", true, 0.35f, 0.30f, 0f, 0f, true);
            _chocs = Particules("Chocs", true, 0.28f, 0.7f, 0f, 0f, false);
            _confettis = Particules("Confettis", false, 2.4f, 0.035f, 5.5f, 0.9f, false);
            ConstruireSons();

            if (decor != null && decor.VolumeEffets != null)
            {
                decor.VolumeEffets.profile.TryGet(out _aberration);
            }

            if (balle != null)
            {
                balle.SurFrappe += Frappe;
                balle.SurRebondTable += RebondTable;
                balle.SurFilet += Filet;
                balle.SurSol += Sol;
                balle.SurObstacle += Obstacle;
                balle.SurTeleportation += () => { if (_trainee != null) _trainee.Clear(); };
            }
            if (match != null)
            {
                match.SurPoint += Point;
                match.SurFinPartie += FinPartie;
            }
        }

        // ------------------------------------------------------------------
        // Construction
        // ------------------------------------------------------------------

        private void ConstruireBalle()
        {
            if (balle == null) return;

            _trainee = balle.gameObject.AddComponent<TrailRenderer>();
            _trainee.time = 0.20f;
            _trainee.startWidth = 0.046f;
            _trainee.endWidth = 0f;
            _trainee.numCapVertices = 4;
            _trainee.minVertexDistance = 0.01f;
            _trainee.shadowCastingMode = ShadowCastingMode.Off;
            _trainee.receiveShadows = false;
            _trainee.material = FabriqueMateriau.CreerAdditif();
            RegleTrainee(new Color(1f, 0.8f, 0.3f));

            GameObject go = new GameObject("Halo");
            go.transform.SetParent(balle.transform, false);
            _halo = go.AddComponent<Light>();
            _halo.type = LightType.Point;
            _halo.color = new Color(1f, 0.85f, 0.5f);
            _halo.range = 0.45f;
            _halo.intensity = 0.5f;
            _halo.shadows = LightShadows.None;
        }

        private void RegleTrainee(Color couleur)
        {
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(couleur, 0.25f),
                        new GradientColorKey(couleur, 1f) },
                new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.5f, 0.4f),
                        new GradientAlphaKey(0f, 1f) });
            _trainee.colorGradient = g;
        }

        private ParticleSystem Particules(string nom, bool anneau, float duree, float taille,
                                          float vitesse, float gravite, bool aPlat)
        {
            GameObject go = new GameObject(nom);
            go.transform.SetParent(transform, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.startLifetime = anneau ? new ParticleSystem.MinMaxCurve(duree)
                                        : new ParticleSystem.MinMaxCurve(duree * 0.5f, duree);
            main.startSpeed = anneau ? new ParticleSystem.MinMaxCurve(0f)
                                     : new ParticleSystem.MinMaxCurve(vitesse * 0.3f, vitesse);
            main.startSize = anneau ? new ParticleSystem.MinMaxCurve(taille)
                                    : new ParticleSystem.MinMaxCurve(taille * 0.5f, taille);
            main.gravityModifier = gravite;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 600;
            main.useUnscaledTime = false;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false;

            ParticleSystem.ShapeModule forme = ps.shape;
            forme.enabled = !anneau;
            forme.shapeType = ParticleSystemShapeType.Sphere;
            forme.radius = 0.015f;

            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.7f, 0.5f), new GradientAlphaKey(0f, 1f) });
            ParticleSystem.ColorOverLifetimeModule couleur = ps.colorOverLifetime;
            couleur.enabled = true;
            couleur.color = new ParticleSystem.MinMaxGradient(g);

            if (anneau)
            {
                ParticleSystem.SizeOverLifetimeModule grandit = ps.sizeOverLifetime;
                grandit.enabled = true;
                grandit.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.12f, 1f, 1f));
            }

            ParticleSystemRenderer rendu = ps.GetComponent<ParticleSystemRenderer>();
            rendu.renderMode = aPlat ? ParticleSystemRenderMode.HorizontalBillboard
                                     : ParticleSystemRenderMode.Billboard;
            rendu.material = FabriqueMateriau.CreerAdditif(anneau);
            rendu.shadowCastingMode = ShadowCastingMode.Off;

            ps.Play();
            return ps;
        }

        private void Emettre(ParticleSystem ps, Vector3 position, Color couleur, int nombre)
        {
            if (ps == null) return;
            ps.transform.position = position;
            ParticleSystem.MainModule main = ps.main;
            main.startColor = couleur;
            ps.Emit(nombre);
        }

        // ------------------------------------------------------------------
        // Réactions aux événements du jeu
        // ------------------------------------------------------------------

        private static Color CouleurCote(int cote)
        {
            return cote == 0 ? ConstructeurScene.COULEUR_GAUCHE : ConstructeurScene.COULEUR_DROITE;
        }

        private void Frappe(Vector3 point, Vector3 vitesse, int cote)
        {
            Color c = CouleurCote(cote);
            float force = vitesse.magnitude;
            bool smash = force >= ConfigJeu.VITESSE_SMASH;

            RegleTrainee(Color.Lerp(new Color(1f, 0.8f, 0.3f), c, 0.75f));
            if (_halo != null) _halo.color = Color.Lerp(Color.white, c, 0.6f);
            Emettre(_etincelles, point, Color.Lerp(c, Color.white, 0.3f) * 2f, smash ? 46 : 16);

            if (smash)
            {
                Emettre(_chocs, point, c * 1.2f, 1);
                Jouer(_sonSmash, 1f, Random.Range(0.96f, 1.04f));
                Ralentir(0.10f, 0.12f);
                _aberrationForce = 1f;
                if (decor != null)
                {
                    if (decor.CameraJeu != null)
                    {
                        decor.CameraJeu.Secouer(0.045f);
                        decor.CameraJeu.Zoomer(1f);
                    }
                    decor.Flash(0.5f);
                }
                if (SurSmash != null) SurSmash(cote);
            }
            else
            {
                // Plus la frappe est forte, plus le « toc » est fort et légèrement plus aigu.
                float f = Mathf.InverseLerp(2f, ConfigJeu.VITESSE_SMASH, force);
                Jouer(_sonRaquette, Mathf.Lerp(0.45f, 0.85f, f), Random.Range(0.97f, 1.03f) * Mathf.Lerp(0.96f, 1.05f, f));
            }
        }

        private void RebondTable(Vector3 point, int cote)
        {
            float v = balle != null ? balle.NormeVitesse : 4f;
            if (v < 0.8f) return;
            // Onde discrète : trop lumineuse, le bloom en faisait un halo blanc qui cachait la balle.
            Emettre(_ondes, point + Vector3.up * 0.004f, new Color(1f, 1f, 1f, 0.55f) * 0.8f, 1);
            Emettre(_etincelles, point + Vector3.up * 0.01f, new Color(1.6f, 1.6f, 1.6f), 5);
            Jouer(_sonTable, Mathf.Lerp(0.35f, 0.75f, Mathf.InverseLerp(1f, 10f, v)), Random.Range(0.97f, 1.03f));
        }

        private void Sol(Vector3 point)
        {
            // La balle qui roule par terre rebondit très souvent : on ne joue que les vrais rebonds.
            float v = balle != null ? balle.NormeVitesse : 2f;
            if (v < 0.6f) return;
            Jouer(_sonSol, Mathf.Lerp(0.12f, 0.45f, Mathf.InverseLerp(0.6f, 6f, v)), Random.Range(0.95f, 1.05f), 0.08f);
        }

        private void Filet(Vector3 point)
        {
            Emettre(_etincelles, point, new Color(1.5f, 1.5f, 1.5f), 10);
            Jouer(_sonFilet, 0.6f, Random.Range(0.97f, 1.03f), 0.1f);
        }

        private void Obstacle(Vector3 point)
        {
            Emettre(_etincelles, point, ConstructeurScene.COULEUR_ACCENT * 2.5f, 30);
            Emettre(_chocs, point, ConstructeurScene.COULEUR_ACCENT * 1.1f, 1);
            Jouer(_sonObstacle, 0.55f, Random.Range(0.95f, 1.05f), 0.1f);
            if (decor != null && decor.CameraJeu != null) decor.CameraJeu.Secouer(0.02f);
        }

        private void Point(int gagnant, string raison)
        {
            Color c = CouleurCote(gagnant);
            float x = ConfigJeu.Signe(gagnant) * 1.6f;

            // Deux gerbes de confettis, aux couleurs du joueur qui marque.
            for (int i = -1; i <= 1; i += 2)
            {
                Emettre(_confettis, new Vector3(x, 1.5f, i * 0.9f), c * 1.1f, 35);
                Emettre(_confettis, new Vector3(x, 1.5f, i * 0.9f), Color.white * 0.9f, 12);
            }

            Ralentir(0.55f, 0.35f);
            // Pas de mélodie de point : seulement le public, qui varie un peu à chaque point.
            Jouer(_sonPublic, 0.5f, Random.Range(0.96f, 1.04f), 0.3f);

            if (decor != null)
            {
                decor.Flash(1f);
                if (decor.Foule != null)
                {
                    // Les supporters du joueur qui marque se lèvent ; les autres restent assis.
                    decor.Foule.Exciter(gagnant, 1.25f);
                }
                if (decor.CameraJeu != null) decor.CameraJeu.Secouer(0.02f);
            }
        }

        private void FinPartie(int vainqueur)
        {
            Color c = CouleurCote(vainqueur);
            for (int i = -2; i <= 2; i++)
            {
                Emettre(_confettis, new Vector3(i * 0.9f, 1.8f, 0f), c * 1.1f, 35);
                Emettre(_confettis, new Vector3(i * 0.9f, 1.8f, 0f), Color.white * 0.9f, 10);
            }
            // Victoire : grande clameur et applaudissements nourris.
            Jouer(_sonPublicFin, 0.85f, 1f, 0.3f);
            Jouer(_sonApplaudissements, 0.7f, 1f, 0.3f);
            if (decor != null && decor.Foule != null) decor.Foule.Exciter(vainqueur, 4f);
        }

        // ------------------------------------------------------------------
        // Ralenti
        // ------------------------------------------------------------------

        /// <summary>Ralentit le temps pendant une durée donnée (en temps réel).</summary>
        public void Ralentir(float duree, float facteur)
        {
            if (duree < _ralenti && facteur >= _facteurRalenti) return;
            _ralenti = duree;
            _facteurRalenti = facteur;
        }

        private void Update()
        {
            // Le ralenti ne s'applique pas quand le jeu est en pause.
            if (Time.timeScale > 0f)
            {
                if (_ralenti > 0f)
                {
                    _ralenti -= Time.unscaledDeltaTime;
                    Time.timeScale = ReglagesPartie.vitesseJeu * _facteurRalenti;
                }
                else
                {
                    _facteurRalenti = 1f;
                    Time.timeScale = ReglagesPartie.vitesseJeu;
                }
            }

            if (_aberration != null)
            {
                _aberrationForce = Mathf.MoveTowards(_aberrationForce, 0f, Time.unscaledDeltaTime * 3f);
                _aberration.intensity.value = _aberrationForce * 0.6f;
            }

            if (_halo != null && balle != null)
            {
                // Lueur discrète : plus forte, elle blanchissait la table et
                // noyait la balle dans un halo (surtout en vue de dessus).
                _halo.intensity = 0.35f + Mathf.Min(balle.NormeVitesse, 14f) * 0.03f;
            }

        }

        // ------------------------------------------------------------------
        // Sons synthétisés
        // ------------------------------------------------------------------

        private void Jouer(AudioClip clip, float volume, float hauteur, float intervalleMin = 0.035f)
        {
            if (_audio == null) return;
            _audio.Jouer(clip, volume, hauteur, intervalleMin);
        }

        private void ConstruireSons()
        {
            _audio = gameObject.AddComponent<LecteurSons>();
            _audio.volumeGeneral = 0.75f;

            _sonRaquette = Synthe.Raquette();
            _sonTable = Synthe.Table();
            _sonSol = Synthe.Sol();
            _sonFilet = Synthe.Filet();
            _sonSmash = Synthe.Smash();
            _sonObstacle = Synthe.Obstacle();
            _sonPublic = Synthe.Public(1.8f, 7);
            _sonPublicFin = Synthe.Public(4.0f, 8);
            _sonApplaudissements = Synthe.Applaudissements(4.5f, 9);
        }
    }
}
