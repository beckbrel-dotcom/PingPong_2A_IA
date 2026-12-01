using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PingPongIA
{
    /// <summary>
    /// Construit tout le décor par le code : table, filet, sol, arène,
    /// gradins, public, néons, lumières, caméra et post-traitement.
    /// Rien n'est placé à la main dans l'éditeur : le décor entier se lit
    /// et se modifie dans ce fichier.
    /// </summary>
    public class ConstructeurScene : MonoBehaviour
    {
        public static Color COULEUR_GAUCHE { get { return ReglagesPartie.Couleur(0); } }
        public static Color COULEUR_DROITE { get { return ReglagesPartie.Couleur(1); } }
        public static readonly Color COULEUR_ACCENT = new Color(0.75f, 0.35f, 1f);

        public ControleurCamera CameraJeu { get; private set; }
        public PublicAnime Foule { get; private set; }
        public Volume VolumeEffets { get; private set; }
        public Light LumiereGauche { get; private set; }
        public Light LumiereDroite { get; private set; }

        private readonly List<Material> _neons = new List<Material>();
        private readonly List<int> _cotesNeons = new List<int>();
        private readonly List<float> _forcesNeons = new List<float>();
        private float _flash;

        public void Construire()
        {
            ConstruireTable();
            ConstruireFilet();
            ConstruireSol();
            ConstruireArene();
            ConstruirePublic();
            ConstruireLumieres();
            ConstruireCamera();
        }

        // ------------------------------------------------------------------
        // Outils
        // ------------------------------------------------------------------

        private GameObject Cube(string nom, Transform parent, Vector3 position, Vector3 echelle,
                                Material materiau, bool ombre = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = nom;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = echelle;
            MeshRenderer rendu = go.GetComponent<MeshRenderer>();
            rendu.sharedMaterial = materiau;
            if (!ombre) rendu.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private Transform Groupe(string nom)
        {
            GameObject g = new GameObject(nom);
            g.transform.SetParent(transform, false);
            return g.transform;
        }

        /// <summary>Crée un néon : un matériau lumineux qui pulse et s'embrase à chaque point.</summary>
        private Material Neon(int cote, float intensite)
        {
            Material m = FabriqueMateriau.CreerLueur(CouleurNeon(cote), intensite);
            _neons.Add(m);
            _cotesNeons.Add(cote);
            _forcesNeons.Add(intensite);
            return m;
        }

        /// <summary>0 : couleur du joueur de gauche, 1 : de droite, 2 : couleur d'accent.</summary>
        private static Color CouleurNeon(int cote)
        {
            return cote == 0 ? COULEUR_GAUCHE : (cote == 1 ? COULEUR_DROITE : COULEUR_ACCENT);
        }

        /// <summary>Embrase les néons de l'arène (appelé quand un point est marqué).</summary>
        public void Flash(float force)
        {
            _flash = Mathf.Max(_flash, force);
        }

        private void Update()
        {
            _flash = Mathf.MoveTowards(_flash, 0f, Time.unscaledDeltaTime * 1.6f);
            float pulsation = 1f + 0.12f * Mathf.Sin(Time.unscaledTime * 1.7f);
            for (int i = 0; i < _neons.Count; i++)
            {
                FabriqueMateriau.RegleLueur(_neons[i], CouleurNeon(_cotesNeons[i]),
                                            _forcesNeons[i] * (pulsation + _flash * 1.2f));
            }
            // Les projecteurs suivent la couleur choisie par chaque joueur.
            if (LumiereGauche != null) LumiereGauche.color = COULEUR_GAUCHE;
            if (LumiereDroite != null) LumiereDroite.color = COULEUR_DROITE;
        }

        // ------------------------------------------------------------------
        // Table et filet
        // ------------------------------------------------------------------

        private void ConstruireTable()
        {
            Transform table = Groupe("Table");
            float h = ConfigJeu.HAUTEUR_TABLE;
            float L = ConfigJeu.LONGUEUR_TABLE;
            float l = ConfigJeu.LARGEUR_TABLE;

            // Plateau mat (comme une vraie table) : trop brillant, il renvoyait le reflet
            // des projecteurs en grande tache blanche, surtout vu d'en haut.
            Material plateau = FabriqueMateriau.Creer(new Color(0.03f, 0.16f, 0.36f), 0f, 0.45f);
            Material chant = FabriqueMateriau.Creer(new Color(0.02f, 0.03f, 0.06f), 0.4f, 0.6f);
            Material ligne = FabriqueMateriau.CreerLueur(Color.white, 1.25f);
            Material pied = FabriqueMateriau.Creer(new Color(0.07f, 0.08f, 0.10f), 0.8f, 0.6f);

            Cube("Plateau", table, new Vector3(0f, h - 0.012f, 0f), new Vector3(L, 0.024f, l), plateau);
            Cube("Chant", table, new Vector3(0f, h - 0.037f, 0f), new Vector3(L + 0.02f, 0.026f, l + 0.02f), chant);

            // Lignes blanches réglementaires : 2 cm sur les bords, 3 mm au centre.
            float y = h + 0.0008f;
            float e = 0.0016f;
            Cube("LigneLoin", table, new Vector3(0f, y, -l * 0.5f + 0.01f), new Vector3(L, e, 0.02f), ligne, false);
            Cube("LigneProche", table, new Vector3(0f, y, l * 0.5f - 0.01f), new Vector3(L, e, 0.02f), ligne, false);
            Cube("LigneGauche", table, new Vector3(-L * 0.5f + 0.01f, y, 0f), new Vector3(0.02f, e, l), ligne, false);
            Cube("LigneDroite", table, new Vector3(L * 0.5f - 0.01f, y, 0f), new Vector3(0.02f, e, l), ligne, false);
            Cube("LigneCentrale", table, new Vector3(0f, y, 0f), new Vector3(L, e, 0.008f), ligne, false);

            // Liseré lumineux sous le plateau, aux couleurs des deux joueurs.
            Material liserG = Neon(0, 2.4f);
            Material liserD = Neon(1, 2.4f);
            Cube("NeonGauche", table, new Vector3(-L * 0.25f, h - 0.056f, 0f),
                 new Vector3(L * 0.5f - 0.04f, 0.012f, l - 0.06f), liserG, false);
            Cube("NeonDroit", table, new Vector3(L * 0.25f, h - 0.056f, 0f),
                 new Vector3(L * 0.5f - 0.04f, 0.012f, l - 0.06f), liserD, false);

            // Piètement.
            for (int i = -1; i <= 1; i += 2)
            {
                float x = i * (L * 0.5f - 0.45f);
                Cube("Pied", table, new Vector3(x, (h - 0.06f) * 0.5f, 0f),
                     new Vector3(0.07f, h - 0.06f, 0.07f), pied);
                Cube("Semelle", table, new Vector3(x, 0.02f, 0f), new Vector3(0.09f, 0.04f, l * 0.8f), pied);
                Cube("Traverse", table, new Vector3(x, h - 0.09f, 0f), new Vector3(0.06f, 0.05f, l * 0.85f), pied);
            }
        }

        private void ConstruireFilet()
        {
            Transform filet = Groupe("Filet");
            float h = ConfigJeu.HAUTEUR_TABLE;
            float largeur = ConfigJeu.LARGEUR_TABLE + 2f * ConfigJeu.DEBORD_FILET;

            Material maille = FabriqueMateriau.Creer(new Color(0.02f, 0.03f, 0.05f), 0f, 0.2f);
            Material bande = FabriqueMateriau.CreerLueur(Color.white, 1.4f);
            Material poteau = FabriqueMateriau.Creer(new Color(0.1f, 0.1f, 0.12f), 0.8f, 0.6f);

            // Mailles : une grille de fils fins.
            for (int i = 0; i <= 44; i++)
            {
                float z = -largeur * 0.5f + largeur * i / 44f;
                Cube("FilV", filet, new Vector3(0f, h + ConfigJeu.HAUTEUR_FILET * 0.5f, z),
                     new Vector3(0.003f, ConfigJeu.HAUTEUR_FILET, 0.003f), maille, false);
            }
            for (int j = 1; j < 5; j++)
            {
                Cube("FilH", filet, new Vector3(0f, h + ConfigJeu.HAUTEUR_FILET * j / 5f, 0f),
                     new Vector3(0.003f, 0.003f, largeur), maille, false);
            }

            Cube("Bande", filet, new Vector3(0f, h + ConfigJeu.HAUTEUR_FILET - 0.006f, 0f),
                 new Vector3(0.006f, 0.014f, largeur), bande, false);

            for (int i = -1; i <= 1; i += 2)
            {
                Cube("Poteau", filet, new Vector3(0f, h + ConfigJeu.HAUTEUR_FILET * 0.5f - 0.01f, i * largeur * 0.5f),
                     new Vector3(0.02f, ConfigJeu.HAUTEUR_FILET + 0.03f, 0.02f), poteau);
            }
        }

        // ------------------------------------------------------------------
        // Sol et arène
        // ------------------------------------------------------------------

        private void ConstruireSol()
        {
            Transform sol = Groupe("Sol");

            Material fond = FabriqueMateriau.Creer(new Color(0.015f, 0.02f, 0.035f), 0.2f, 0.55f);
            Material aire = FabriqueMateriau.Creer(new Color(0.10f, 0.02f, 0.05f), 0.1f, 0.62f);

            Cube("SolArene", sol, new Vector3(0f, -0.05f, 0f), new Vector3(40f, 0.1f, 40f), fond, false);
            Cube("AireDeJeu", sol, new Vector3(0f, 0.002f, 0f), new Vector3(7.6f, 0.004f, 4.4f), aire, false);

            // Cadre lumineux de l'aire de jeu : une moitié par joueur.
            Material g = Neon(0, 2.0f);
            Material d = Neon(1, 2.0f);
            float y = 0.008f;
            Cube("CadreG1", sol, new Vector3(-1.9f, y, -2.2f), new Vector3(3.8f, 0.01f, 0.03f), g, false);
            Cube("CadreG2", sol, new Vector3(-1.9f, y, 2.2f), new Vector3(3.8f, 0.01f, 0.03f), g, false);
            Cube("CadreG3", sol, new Vector3(-3.8f, y, 0f), new Vector3(0.03f, 0.01f, 4.43f), g, false);
            Cube("CadreD1", sol, new Vector3(1.9f, y, -2.2f), new Vector3(3.8f, 0.01f, 0.03f), d, false);
            Cube("CadreD2", sol, new Vector3(1.9f, y, 2.2f), new Vector3(3.8f, 0.01f, 0.03f), d, false);
            Cube("CadreD3", sol, new Vector3(3.8f, y, 0f), new Vector3(0.03f, 0.01f, 4.43f), d, false);
        }

        private void ConstruireArene()
        {
            Transform arene = Groupe("Arene");

            Material mur = FabriqueMateriau.Creer(new Color(0.03f, 0.035f, 0.06f), 0.1f, 0.35f);
            Material gradin = FabriqueMateriau.Creer(new Color(0.05f, 0.06f, 0.10f), 0f, 0.3f);
            Material separateur = FabriqueMateriau.Creer(new Color(0.02f, 0.02f, 0.03f), 0.5f, 0.6f);

            // Séparations basses autour de l'aire de jeu, comme en compétition.
            Material logo = Neon(2, 1.5f);
            for (int i = -2; i <= 2; i++)
            {
                Cube("Separation", arene, new Vector3(i * 1.5f, 0.35f, 2.5f), new Vector3(1.42f, 0.7f, 0.04f), separateur);
                Cube("Bandeau", arene, new Vector3(i * 1.5f, 0.35f, 2.475f), new Vector3(1.0f, 0.05f, 0.01f), logo, false);
            }
            for (int i = -1; i <= 1; i++)
            {
                Cube("SeparationG", arene, new Vector3(-4.1f, 0.35f, i * 1.5f), new Vector3(0.04f, 0.7f, 1.42f), separateur);
                Cube("SeparationD", arene, new Vector3(4.1f, 0.35f, i * 1.5f), new Vector3(0.04f, 0.7f, 1.42f), separateur);
            }

            // Gradins sur trois côtés (le quatrième est celui de la caméra).
            for (int r = 0; r < 6; r++)
            {
                float y = 0.3f + r * 0.45f;
                float recul = r * 0.8f;
                Cube("GradinFond", arene, new Vector3(0f, y, 4.0f + recul), new Vector3(15f + recul * 2f, 0.45f, 0.8f), gradin);
                Cube("GradinGauche", arene, new Vector3(-6.0f - recul, y, -0.5f), new Vector3(0.8f, 0.45f, 9f), gradin);
                Cube("GradinDroit", arene, new Vector3(6.0f + recul, y, -0.5f), new Vector3(0.8f, 0.45f, 9f), gradin);
            }

            // Murs et plafond technique.
            Cube("MurFond", arene, new Vector3(0f, 5f, -9.5f), new Vector3(30f, 10f, 0.3f), mur);
            Cube("MurGauche", arene, new Vector3(-11.5f, 5f, 0f), new Vector3(0.3f, 10f, 22f), mur);
            Cube("MurDroit", arene, new Vector3(11.5f, 5f, 0f), new Vector3(0.3f, 10f, 22f), mur);
            Cube("MurCamera", arene, new Vector3(0f, 5f, 9.5f), new Vector3(30f, 10f, 0.3f), mur);

            // Grands néons verticaux sur les murs.
            for (int i = -5; i <= 5; i++)
            {
                Material m = Neon(i < 0 ? 0 : (i > 0 ? 1 : 2), 2.2f);
                Cube("NeonMur", arene, new Vector3(i * 2.2f, 6.2f, 9.3f), new Vector3(0.10f, 3.2f, 0.05f), m, false);
            }
            for (int i = -3; i <= 3; i++)
            {
                Cube("NeonMurG", arene, new Vector3(-11.3f, 6.2f, i * 2.4f), new Vector3(0.05f, 3.2f, 0.10f),
                     Neon(0, 2.2f), false);
                Cube("NeonMurD", arene, new Vector3(11.3f, 6.2f, i * 2.4f), new Vector3(0.05f, 3.2f, 0.10f),
                     Neon(1, 2.2f), false);
            }

            // Rampe d'éclairage au-dessus de la table.
            Material rampe = FabriqueMateriau.Creer(new Color(0.04f, 0.04f, 0.05f), 0.9f, 0.5f);
            Material tube = FabriqueMateriau.CreerLueur(new Color(1f, 0.96f, 0.9f), 3.2f);
            Cube("Rampe", arene, new Vector3(0f, 4.3f, 0f), new Vector3(4.6f, 0.08f, 2.4f), rampe, false);
            for (int i = -1; i <= 1; i++)
            {
                Cube("Tube", arene, new Vector3(i * 1.4f, 4.25f, 0f), new Vector3(0.08f, 0.03f, 2.0f), tube, false);
            }
        }

        // ------------------------------------------------------------------
        // Public
        // ------------------------------------------------------------------

        private void ConstruirePublic()
        {
            Transform racine = Groupe("Public");
            Foule = racine.gameObject.AddComponent<PublicAnime>();

            // Huit supporters différents, chacun figé dans quatre poses
            // (assis, puis trois poses debout, bras levés).
            List<Mesh[]> poses = new List<Mesh[]>();
            List<Material[]> habits = new List<Material[]>();
            for (int type = 0; type < 8; type++)
            {
                Mesh[] maillages = new Mesh[PublicAnime.POSES];
                Material[] materiaux = null;
                for (int pose = 0; pose < PublicAnime.POSES; pose++)
                {
                    GameObject prefab = Resources.Load<GameObject>("Humains/Foule_" + type + "_" + pose);
                    if (prefab == null) { maillages = null; break; }
                    maillages[pose] = prefab.GetComponent<MeshFilter>().sharedMesh;
                    materiaux = prefab.GetComponent<MeshRenderer>().sharedMaterials;
                }
                if (maillages == null) continue;
                poses.Add(maillages);
                habits.Add(materiaux);
            }
            if (poses.Count == 0)
            {
                Debug.LogError("Supporters introuvables dans Resources/Humains.");
                return;
            }
            Foule.poses = poses;

            // Chaque camp agite des bâtons lumineux à la couleur de son favori.
            Material[] batons = { Neon(0, 2.4f), Neon(1, 2.4f) };

            System.Random alea = new System.Random(2026);
            for (int r = 0; r < 6; r++)
            {
                float y = 0.3f + r * 0.45f + 0.225f;
                float recul = r * 0.8f;

                // Fond.
                float demi = 7.2f + recul;
                for (float x = -demi; x <= demi; x += 0.62f)
                {
                    Spectateur(racine, new Vector3(x + Decalage(alea), y, 4.0f + recul), 180f, poses, habits, batons, alea);
                }
                // Côtés.
                for (float z = -4.4f; z <= 3.6f; z += 0.62f)
                {
                    Spectateur(racine, new Vector3(-6.0f - recul, y, z + Decalage(alea)), 90f, poses, habits, batons, alea);
                    Spectateur(racine, new Vector3(6.0f + recul, y, z + Decalage(alea)), -90f, poses, habits, batons, alea);
                }
            }
        }

        private static float Decalage(System.Random alea)
        {
            return (float)(alea.NextDouble() - 0.5) * 0.16f;
        }

        /// <summary>Un supporter assis au bord de son gradin, les pieds sur le gradin du dessous.</summary>
        private void Spectateur(Transform parent, Vector3 position, float angle, List<Mesh[]> poses,
                                List<Material[]> habits, Material[] batons, System.Random alea)
        {
            if (alea.NextDouble() < 0.10) return;   // quelques places vides

            int type = alea.Next(poses.Count);
            int camp = position.x < 0f ? 0 : 1;     // chaque moitié de salle a son favori

            GameObject spectateur = new GameObject("Supporter");
            spectateur.transform.SetParent(parent, false);
            Quaternion rotation = Quaternion.Euler(0f, angle + (float)(alea.NextDouble() - 0.5) * 16f, 0f);
            spectateur.transform.localRotation = rotation;
            spectateur.transform.localPosition = position + rotation * new Vector3(0f, PublicAnime.HAUTEUR_ASSISE, 0.12f);
            float taille = 0.95f + (float)alea.NextDouble() * 0.1f;
            spectateur.transform.localScale = Vector3.one * taille;

            MeshFilter filtre = spectateur.AddComponent<MeshFilter>();
            filtre.sharedMesh = poses[type][0];
            MeshRenderer rendu = spectateur.AddComponent<MeshRenderer>();
            rendu.sharedMaterials = habits[type];
            rendu.shadowCastingMode = ShadowCastingMode.Off;

            GameObject baton = null;
            if (alea.NextDouble() < 0.4)
            {
                baton = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(baton.GetComponent<Collider>());
                baton.transform.SetParent(spectateur.transform, false);
                baton.transform.localPosition = new Vector3(0.24f, 2.0f, 0.1f);
                baton.transform.localRotation = Quaternion.Euler(0f, 0f, -18f);
                baton.transform.localScale = new Vector3(0.035f, 0.42f, 0.035f);
                MeshRenderer rb = baton.GetComponent<MeshRenderer>();
                rb.sharedMaterial = batons[camp];
                rb.shadowCastingMode = ShadowCastingMode.Off;
                baton.SetActive(false);
            }

            Foule.Ajouter(filtre, type, camp, (float)alea.NextDouble(), baton);
        }

        // ------------------------------------------------------------------
        // Lumières, caméra, post-traitement
        // ------------------------------------------------------------------

        private Light Projecteur(string nom, Vector3 position, Vector3 vise, Color couleur,
                                 float intensite, float angle, bool ombres)
        {
            GameObject go = new GameObject(nom);
            go.transform.SetParent(transform, false);
            go.transform.position = position;
            go.transform.rotation = Quaternion.LookRotation(vise - position);
            Light l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = couleur;
            l.intensity = intensite;
            l.range = 18f;
            l.spotAngle = angle;
            l.innerSpotAngle = angle * 0.3f;   // bord du faisceau plus doux (plus d'anneaux au sol)
            l.shadows = ombres ? LightShadows.Soft : LightShadows.None;
            return l;
        }

        private void ConstruireLumieres()
        {
            // Lumière principale : elle tombe de la rampe et porte les ombres.
            GameObject go = new GameObject("LumierePrincipale");
            go.transform.SetParent(transform, false);
            go.transform.rotation = Quaternion.Euler(68f, 160f, 0f);
            Light soleil = go.AddComponent<Light>();
            soleil.type = LightType.Directional;
            soleil.color = new Color(1f, 0.96f, 0.90f);
            soleil.intensity = 1.7f;
            soleil.shadows = LightShadows.Soft;
            soleil.shadowStrength = 0.75f;

            // Un projecteur coloré par joueur.
            LumiereGauche = Projecteur("ProjecteurGauche", new Vector3(-5.5f, 4.6f, -2.5f),
                                       new Vector3(-1.2f, 0.4f, 0f), COULEUR_GAUCHE, 16f, 46f, false);
            LumiereDroite = Projecteur("ProjecteurDroit", new Vector3(5.5f, 4.6f, -2.5f),
                                       new Vector3(1.2f, 0.4f, 0f), COULEUR_DROITE, 16f, 46f, false);

            // Deux projecteurs blancs éclairent les joueurs, côté caméra.
            Projecteur("FaceGauche", new Vector3(-3.2f, 3.6f, -3.8f), new Vector3(-1.95f, 1.1f, 0.1f),
                       new Color(1f, 0.97f, 0.93f), 17f, 38f, false);
            Projecteur("FaceDroite", new Vector3(3.2f, 3.6f, -3.8f), new Vector3(1.95f, 1.1f, -0.1f),
                       new Color(1f, 0.97f, 0.93f), 17f, 38f, false);

            // Contre-jour violet sur le public.
            Projecteur("ContreJour", new Vector3(0f, 6.5f, 1.5f), new Vector3(0f, 1.2f, 6f),
                       COULEUR_ACCENT, 26f, 110f, false);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.20f, 0.22f, 0.30f);
            RenderSettings.ambientEquatorColor = new Color(0.14f, 0.14f, 0.19f);
            RenderSettings.ambientGroundColor = new Color(0.03f, 0.02f, 0.04f);
            RenderSettings.skybox = null;
        }

        private void ConstruireCamera()
        {
            UnityEngine.Camera cam = UnityEngine.Camera.main;
            if (cam == null)
            {
                GameObject go = new GameObject("Main Camera");
                go.tag = "MainCamera";
                cam = go.AddComponent<UnityEngine.Camera>();
                go.AddComponent<AudioListener>();
            }

            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.01f, 0.012f, 0.025f);
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 80f;
            cam.allowHDR = true;

            UniversalAdditionalCameraData donnees = cam.GetUniversalAdditionalCameraData();
            donnees.renderPostProcessing = true;
            // SMAA plutôt que FXAA : le FXAA rendait toute l'image floue (textures,
            // visages, textes 3D). Les bords des objets sont lissés par le MSAA.
            donnees.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            donnees.antialiasingQuality = AntialiasingQuality.Medium;

            CameraJeu = cam.gameObject.GetComponent<ControleurCamera>();
            if (CameraJeu == null) CameraJeu = cam.gameObject.AddComponent<ControleurCamera>();

            // Post-traitement : c'est le « bloom » qui fait rayonner les néons.
            GameObject goVolume = new GameObject("PostTraitement");
            goVolume.transform.SetParent(transform, false);
            VolumeEffets = goVolume.AddComponent<Volume>();
            VolumeEffets.isGlobal = true;
            VolumeProfile profil = ScriptableObject.CreateInstance<VolumeProfile>();
            VolumeEffets.profile = profil;

            Bloom bloom = profil.Add<Bloom>(true);
            bloom.threshold.value = 1.0f;
            bloom.intensity.value = 1.1f;
            bloom.scatter.value = 0.72f;
            // Bloom calculé en quart de résolution : même rendu des néons, bien moins coûteux.
            bloom.downscale.value = BloomDownscaleMode.Quarter;
            bloom.maxIterations.value = 5;

            Tonemapping tons = profil.Add<Tonemapping>(true);
            tons.mode.value = TonemappingMode.ACES;

            Vignette vignette = profil.Add<Vignette>(true);
            vignette.intensity.value = 0.30f;
            vignette.smoothness.value = 0.45f;

            ColorAdjustments couleurs = profil.Add<ColorAdjustments>(true);
            couleurs.postExposure.value = 0.25f;
            couleurs.contrast.value = 12f;
            couleurs.saturation.value = 14f;

            ChromaticAberration aberration = profil.Add<ChromaticAberration>(true);
            aberration.intensity.value = 0f;   // seulement pendant un smash (sinon franges colorées permanentes)
        }
    }

    /// <summary>
    /// Anime les supporters. Chaque moitié de salle soutient le joueur de
    /// son côté : quand son favori marque, elle se lève, bras en l'air, saute
    /// et agite ses bâtons lumineux ; l'autre moitié reste assise.
    /// </summary>
    public class PublicAnime : MonoBehaviour
    {
        public const int POSES = 4;
        /// <summary>Décalage vertical pour que l'assise du modèle tombe sur le gradin.</summary>
        public const float HAUTEUR_ASSISE = -0.45f;

        public List<Mesh[]> poses;

        private readonly List<MeshFilter> _filtres = new List<MeshFilter>();
        private readonly List<int> _types = new List<int>();
        private readonly List<int> _camps = new List<int>();
        private readonly List<float> _phases = new List<float>();
        private readonly List<float> _bases = new List<float>();
        private readonly List<int> _poseActuelle = new List<int>();
        private readonly List<GameObject> _batons = new List<GameObject>();
        private readonly float[] _excitation = new float[2];

        public void Ajouter(MeshFilter filtre, int type, int camp, float phase, GameObject baton)
        {
            _filtres.Add(filtre);
            _types.Add(type);
            _camps.Add(camp);
            _phases.Add(phase);
            _bases.Add(filtre.transform.localPosition.y);
            _poseActuelle.Add(0);
            _batons.Add(baton);
        }

        /// <summary>Fait réagir toute la salle (0 = calme, 1 = debout).</summary>
        public void Exciter(float force)
        {
            Exciter(0, force);
            Exciter(1, force);
        }

        /// <summary>Fait réagir les supporters d'un joueur.</summary>
        public void Exciter(int camp, float force)
        {
            _excitation[camp] = Mathf.Max(_excitation[camp], force);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _excitation[0] = Mathf.MoveTowards(_excitation[0], 0f, dt * 0.5f);
            _excitation[1] = Mathf.MoveTowards(_excitation[1], 0f, dt * 0.5f);

            float t = Time.time;
            for (int i = 0; i < _filtres.Count; i++)
            {
                float e = _excitation[_camps[i]];
                float phase = _phases[i];
                // Les plus enthousiastes se lèvent les premiers et se rassoient les derniers.
                bool debout = e > 0.12f + phase * 0.55f;
                int pose = debout ? 1 + (int)(t * 3.5f + phase * 3f) % 3 : 0;
                if (pose != _poseActuelle[i])
                {
                    _poseActuelle[i] = pose;
                    _filtres[i].sharedMesh = poses[_types[i]][pose];
                    if (_batons[i] != null) _batons[i].SetActive(debout);
                }
                if (debout || _bases[i] != _filtres[i].transform.localPosition.y)
                {
                    Vector3 p = _filtres[i].transform.localPosition;
                    p.y = _bases[i] + (debout ? Mathf.Abs(Mathf.Sin(t * 8f + phase * 6.28f)) * 0.13f * Mathf.Min(1f, e) : 0f);
                    _filtres[i].transform.localPosition = p;
                }
            }
        }
    }
}
