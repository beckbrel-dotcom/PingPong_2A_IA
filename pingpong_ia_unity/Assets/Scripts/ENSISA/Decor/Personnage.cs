using UnityEngine;

namespace PingPongIA
{
    /// <summary>Un joueur de légende : son nom, son surnom et son modèle 3D.</summary>
    public class ProfilPersonnage
    {
        public string nom;
        public string titre;
        /// <summary>Nom du modèle (prefab Resources/Humains/Joueur_...).</summary>
        public string modele;
        /// <summary>Vrai si le joueur porte une visière de tennis.</summary>
        public bool visiere;
        public Color couleurVisiere;
        /// <summary>Vrai si le joueur reçoit des baskets modelées (son modèle n'en a pas).</summary>
        public bool baskets;
        public Color dessusBaskets, semelleBaskets;
        /// <summary>Hauteur de l'ourlet du short (fraction de la taille) quand le modèle porte un pantalon long : la jambe est affinée en dessous.</summary>
        public float ourletShort;
        /// <summary>Vrai pour retirer la lanière nouée à la taille du haut (Mina).</summary>
        public bool sansCeinture;

        public ProfilPersonnage(string n, string t, string m)
        {
            nom = n; titre = t; modele = m;
        }

        public ProfilPersonnage AvecVisiere(Color c)
        {
            visiere = true; couleurVisiere = c; return this;
        }

        public ProfilPersonnage AvecBaskets(Color dessus, Color semelle)
        {
            baskets = true; dessusBaskets = dessus; semelleBaskets = semelle; return this;
        }

        public ProfilPersonnage AvecShort(float ourlet)
        {
            ourletShort = ourlet; return this;
        }

        public ProfilPersonnage SansCeinture()
        {
            sansCeinture = true; return this;
        }
    }

    /// <summary>Les personnages du jeu et les couleurs disponibles.</summary>
    public static class Personnages
    {
        public static readonly ProfilPersonnage[] Liste =
        {
            new ProfilPersonnage("Mina",    "La Comète",          "Female_Party_02")
                .AvecBaskets(new Color(1.00f, 0.42f, 0.24f), new Color(0.97f, 0.97f, 0.96f))
                .SansCeinture(),
            // Ourlets : mêmes hauteurs que dans OutilsTenues/tenues.py.
            new ProfilPersonnage("Mamadou", "Le Lion",            "Male_Adult_04")
                .AvecShort(0.315f),
            new ProfilPersonnage("Becker",  "Le Canonnier",       "Male_Adult_12")
                .AvecVisiere(new Color(0.96f, 0.96f, 0.95f))
                .AvecShort(0.30f),
            new ProfilPersonnage("Sofia",   "La Reine du revers", "Female_Adult_17")
                .AvecVisiere(new Color(0.96f, 0.96f, 0.95f))
                .AvecShort(0.43f)
                .AvecBaskets(new Color(0.97f, 0.97f, 0.96f), new Color(0.48f, 0.25f, 0.89f)),
            new ProfilPersonnage("Léa",     "L'Éclair",           "Female_Adult_12"),
            new ProfilPersonnage("Léo",     "Le Mur",             "Sports_Male_04")
                .AvecVisiere(new Color(0.06f, 0.24f, 0.48f))
        };

        public static readonly string[] NomsCouleurs =
            { "Orange", "Bleu", "Vert", "Jaune", "Rose", "Violet", "Turquoise", "Blanc" };

        public static readonly Color[] Couleurs =
        {
            new Color(1.00f, 0.36f, 0.22f), new Color(0.20f, 0.62f, 1.00f), new Color(0.25f, 0.85f, 0.40f),
            new Color(1.00f, 0.80f, 0.15f), new Color(1.00f, 0.35f, 0.65f), new Color(0.62f, 0.40f, 1.00f),
            new Color(0.15f, 0.88f, 0.82f), new Color(0.90f, 0.92f, 0.96f)
        };
    }

    /// <summary>Transmet au personnage la passe de cinématique inverse de l'Animator.</summary>
    public class RelaisIK : MonoBehaviour
    {
        public Personnage personnage;
        private void OnAnimatorIK(int couche)
        {
            if (personnage != null) personnage.CalculerIK();
        }
    }

    /// <summary>
    /// Un joueur humain réaliste (modèle 3D animé, bibliothèque Microsoft
    /// Rocketbox). Il tient réellement sa raquette : elle est calée dans
    /// la paume de la main droite, les doigts refermés sur le manche, et le
    /// bras (cinématique inverse) amène la palette là où la balle est
    /// frappée. Il se tient en garde, jambes fléchies et écartées, suit la
    /// balle du regard, fête ses points (raquette en main), se désole quand
    /// il perd, et fait son numéro quand on le choisit.
    /// </summary>
    public class Personnage : MonoBehaviour
    {
        public Raquette raquette;
        /// <summary>Vrai sur l'écran de sélection : le personnage se tourne vers la caméra.</summary>
        public bool presentation;

        private Animator _anim;
        private Transform _balle;
        private Light _projecteur;
        private Material _matAnneau;
        private Color _couleur;
        private Vector3 _position;
        private float _vitesse, _pas, _retour, _flexion, _spectacle;
        private bool _pret;

        // Squelette : bras droit (raquette), bras gauche (équilibre), doigts.
        private Transform _brasD, _avantBrasD, _mainD, _brasG, _avantBrasG, _mainG;
        private readonly Transform[,] _doigts = new Transform[5, 3];
        private readonly Quaternion[,] _doigtsRepos = new Quaternion[5, 3];
        // Position et orientation de la raquette dans le repère de la main.
        private Vector3 _priseCentre;
        private Quaternion _priseRotation;
        private float _poidsBras;

        // Pause entre deux manches : le joueur va à sa chaise et s'essuie.
        /// <summary>Durée totale de la pause (réaction, aller, serviette, retour), en secondes.</summary>
        public const float DUREE_PAUSE = 8.2f;
        private float _pause = -1f;              // temps écoulé depuis le début de la pause (< 0 : pas de pause)
        private float _poidsServiette;           // bras gauche guidé vers la serviette / le visage
        private float _marche;                   // pas pendant les déplacements de la pause
        private bool _servietteEnMain;
        private GameObject _chaise;
        private Transform _serviettePliee, _servietteMain;
        private Transform _tete;
        // Changement de côté : le joueur marche jusqu'à l'autre bout de la table.
        private bool _changerCote, _arrive, _directe;
        private Vector3[] _chemin;
        private int _etape;
        // Copies de maillage (pieds rentrés dans les baskets), libérées à la reconstruction.
        private readonly System.Collections.Generic.List<Mesh> _copiesMaillages = new System.Collections.Generic.List<Mesh>();

        // Les étapes de la pause (secondes depuis le début).
        private const float P_ALLER = 1.9f, P_PRENDRE = 3.4f, P_ESSUIE = 3.85f, P_REPOSE = 6.3f,
                            P_RETOUR = 6.8f;

        /// <summary>(Re)construit le personnage avec un profil et une couleur.</summary>
        public void Appliquer(ProfilPersonnage profil, Color couleur)
        {
            for (int i = transform.childCount - 1; i >= 0; i--) Destroy(transform.GetChild(i).gameObject);
            foreach (Mesh copie in _copiesMaillages) if (copie != null) Destroy(copie);
            _copiesMaillages.Clear();
            _pret = false;
            _couleur = couleur;
            _pause = -1f;
            _poidsServiette = 0f;
            _servietteEnMain = false;
            // Reconstruit (par exemple après un changement de côté) : il se place
            // directement à son côté, tourné vers la table.
            _changerCote = false;
            _arrive = false;
            _directe = false;
            _position = Vector3.zero;
            if (raquette != null && !presentation)
                transform.rotation = Quaternion.LookRotation(new Vector3(-ConfigJeu.Signe(raquette.cote), 0f, 0f), Vector3.up);

            GameObject prefab = Resources.Load<GameObject>("Humains/Joueur_" + profil.modele);
            if (prefab == null)
            {
                Debug.LogError("Modèle de joueur introuvable : " + profil.modele);
                return;
            }
            GameObject corps = Instantiate(prefab, transform, false);
            corps.name = "Corps";
            _anim = corps.GetComponent<Animator>();
            corps.AddComponent<RelaisIK>().personnage = this;
            foreach (SkinnedMeshRenderer smr in corps.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                smr.updateWhenOffscreen = true;
            }
            _anim.Play("Attente", 0, Random.value);
            if (!TrouverSquelette(corps.transform))
            {
                Debug.LogError("Squelette incomplet : " + profil.modele);
                return;
            }
            MesurerPrise();
            _tete = _anim.GetBoneTransform(HumanBodyBones.Head);
            if (profil.visiere) MettreVisiere(corps, profil.couleurVisiere);
            if (profil.baskets || profil.ourletShort > 0f || profil.sansCeinture)
            {
                RetoucheMaillage ret = new RetoucheMaillage(corps);
                if (profil.sansCeinture) RetirerCeinture(ret);
                if (profil.ourletShort > 0f) AffinerJambes(ret, profil.ourletShort);
                if (profil.baskets) MettreBaskets(ret, corps, profil.dessusBaskets, profil.semelleBaskets);
                ret.Terminer(_copiesMaillages);
            }
            ConstruireChaise();
            _poidsBras = 0f;
            if (raquette != null) raquette.tenue = true;

            // Anneau lumineux au sol, à la couleur choisie.
            GameObject anneau = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            anneau.name = "Anneau";
            Destroy(anneau.GetComponent<Collider>());
            anneau.transform.SetParent(transform, false);
            anneau.transform.localPosition = new Vector3(0f, 0.012f, 0f);
            anneau.transform.localScale = new Vector3(0.7f, 0.004f, 0.7f);
            _matAnneau = FabriqueMateriau.CreerLueur(couleur, 0.9f);
            anneau.GetComponent<MeshRenderer>().sharedMaterial = _matAnneau;
            anneau.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Projecteur du « show » : éteint en temps normal.
            GameObject goLumiere = new GameObject("ProjecteurShow");
            goLumiere.transform.SetParent(transform, false);
            goLumiere.transform.localPosition = new Vector3(0f, 4.2f, 0.6f);
            goLumiere.transform.localRotation = Quaternion.LookRotation(new Vector3(0f, -4.2f, -0.6f));
            _projecteur = goLumiere.AddComponent<Light>();
            _projecteur.type = LightType.Spot;
            _projecteur.spotAngle = 36f;
            _projecteur.range = 7f;
            _projecteur.color = Color.Lerp(couleur, Color.white, 0.7f);
            _projecteur.intensity = 0f;
            _projecteur.shadows = LightShadows.None;

            _pret = true;
        }

        // ------------------------------------------------------------------
        // Réactions
        // ------------------------------------------------------------------

        private void Jouer(string etat, float duree)
        {
            if (!_pret) return;
            _anim.CrossFadeInFixedTime(etat, 0.25f, 0, 0f);
            _retour = duree;
        }

        /// <summary>Le point est fini : le joueur se réjouit ou se désole.</summary>
        public void Reagir(bool gagne)
        {
            Jouer(gagne ? "Joie" + Random.Range(1, 4) : "Peine", gagne ? 2.3f : 2.0f);
        }

        /// <summary>
        /// Pause entre deux manches : après sa réaction, le joueur va à sa
        /// chaise, prend sa serviette de la main gauche (la droite garde la
        /// raquette), s'essuie le visage en reprenant son souffle, la repose
        /// et revient à la table.
        /// </summary>
        public void Pause()
        {
            if (!_pret || presentation || _chaise == null) return;
            _pause = 0f;
        }

        private bool EnPause { get { return _pause >= 0f; } }

        /// <summary>
        /// Changement de côté : le joueur marche jusqu'à l'autre bout de la
        /// table, raquette en main, en longeant la table côté fond (chacun
        /// dans son couloir, pour se croiser sans se heurter). Avec la pause,
        /// il passe d'abord par sa serviette (fin de manche) ; sans, il part
        /// juste après sa réaction au point (manche décisive, à 5 points).
        /// </summary>
        public void ChangerDeCote(bool apresPause)
        {
            if (!_pret || presentation || raquette == null) return;
            float s = ConfigJeu.Signe(raquette.cote);
            float x = ConfigJeu.DEMI_LONGUEUR + 0.56f;                          // derrière la table
            float couloir = ConfigJeu.DEMI_LARGEUR + (raquette.cote == 0 ? 0.45f : 1.00f);
            _chemin = new[]
            {
                new Vector3(s * x, 0f, couloir),
                new Vector3(-s * x, 0f, couloir),
                new Vector3(-s * x, 0f, s * 0.40f)                              // sa place de l'autre côté
            };
            _etape = 0;
            _changerCote = true;
            _arrive = false;
            _directe = !apresPause;
            if (apresPause)
            {
                if (!EnPause) _pause = 0f;
            }
            else
            {
                // Il réagit au point une seconde, puis se met en route.
                _pause = P_RETOUR - 1.0f;
            }
        }

        /// <summary>Vrai tant que le joueur marche vers l'autre côté.</summary>
        public bool ChangementEnCours { get { return _changerCote && !_arrive; } }

        /// <summary>Endroit où le joueur se tient devant sa chaise (la serviette à sa gauche).</summary>
        private Vector3 PlaceChaise()
        {
            // Tourné vers la caméra (z négatif), sa gauche est du côté x positif.
            return new Vector3(_chaise.transform.position.x - 0.48f, 0f, _chaise.transform.position.z - 0.10f);
        }

        // ------------------------------------------------------------------
        // Visière et baskets
        // ------------------------------------------------------------------

        /// <summary>
        /// Sommets du maillage portés par un os (ou ses enfants), dans la pose
        /// de repos du modèle qu'on vient de créer, en coordonnées du monde.
        /// Les cheveux (sous-maillage « opacity ») sont ignorés.
        /// </summary>
        private static System.Collections.Generic.List<Vector3> SommetsDe(GameObject corps, Transform racine)
        {
            var points = new System.Collections.Generic.List<Vector3>();
            foreach (SkinnedMeshRenderer smr in corps.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Mesh m = smr.sharedMesh;
                if (m == null || !m.isReadable) continue;
                Transform[] os = smr.bones;
                Matrix4x4[] liaisons = m.bindposes;
                bool[] garde = new bool[os.Length];
                for (int b = 0; b < os.Length; b++) garde[b] = os[b] != null && os[b].IsChildOf(racine);
                Vector3[] sommets = m.vertices;
                BoneWeight[] poids = m.boneWeights;
                if (poids.Length != sommets.Length) continue;
                bool[] cheveux = new bool[sommets.Length];
                Material[] mats = smr.sharedMaterials;
                for (int sm = 0; sm < m.subMeshCount && sm < mats.Length; sm++)
                {
                    if (mats[sm] == null || !mats[sm].name.ToLower().Contains("opacity")) continue;
                    foreach (int i in m.GetTriangles(sm)) cheveux[i] = true;
                }
                for (int v = 0; v < sommets.Length; v++)
                {
                    if (cheveux[v]) continue;
                    int b = poids[v].boneIndex0;
                    if (b < 0 || b >= os.Length || !garde[b] || poids[v].weight0 < 0.5f) continue;
                    points.Add((os[b].localToWorldMatrix * liaisons[b]).MultiplyPoint3x4(sommets[v]));
                }
            }
            return points;
        }

        /// <summary>
        /// Visière de tennis (dessus ouvert) : un bandeau autour du crâne et
        /// une visière incurvée. Le crâne est mesuré sur le maillage, la
        /// visière s'ajuste donc à chaque personnage ; elle est rattachée à
        /// l'os de la tête et suit tous ses mouvements.
        /// </summary>
        private void MettreVisiere(GameObject corps, Color couleur)
        {
            if (_tete == null) return;
            Vector3 haut = transform.up, avant = transform.forward, droite = transform.right;
            var points = SommetsDe(corps, _tete);

            // Valeurs de secours si le maillage n'est pas lisible.
            float sommet = Vector3.Dot(_tete.position, haut) + 0.17f;
            Vector3 centre = _tete.position;
            float demiLarg = 0.075f, demiProf = 0.09f;
            if (points.Count > 50)
            {
                sommet = float.MinValue;
                foreach (Vector3 p in points) sommet = Mathf.Max(sommet, Vector3.Dot(p, haut));
            }
            // Le bas du bandeau passe 9 cm sous le sommet du crâne (milieu du
            // front) ; on mesure le crâne à cette hauteur, au-dessus des oreilles.
            float bord = sommet - 0.09f;
            if (points.Count > 50)
            {
                float xMin = float.MaxValue, xMax = float.MinValue, zMin = float.MaxValue, zMax = float.MinValue;
                int n = 0;
                foreach (Vector3 p in points)
                {
                    float h = Vector3.Dot(p, haut);
                    if (h < bord - 0.01f || h > bord + 0.035f) continue;
                    float x = Vector3.Dot(p, droite), z = Vector3.Dot(p, avant);
                    xMin = Mathf.Min(xMin, x); xMax = Mathf.Max(xMax, x);
                    zMin = Mathf.Min(zMin, z); zMax = Mathf.Max(zMax, z);
                    n++;
                }
                if (n > 10)
                {
                    demiLarg = Mathf.Clamp(0.5f * (xMax - xMin), 0.06f, 0.11f);
                    demiProf = Mathf.Clamp(0.5f * (zMax - zMin), 0.07f, 0.13f);
                    centre = droite * (0.5f * (xMin + xMax)) + avant * (0.5f * (zMin + zMax));
                }
            }
            centre = centre - haut * Vector3.Dot(centre, haut) + haut * bord;

            GameObject vis = new GameObject("Visiere");
            vis.layer = corps.layer;
            // Inclinée de 12° : l'avant remonte sur le front, l'arrière descend vers la nuque.
            vis.transform.SetPositionAndRotation(centre,
                Quaternion.LookRotation(avant, haut) * Quaternion.Euler(-12f, 0f, 0f));
            vis.AddComponent<MeshFilter>().sharedMesh = MaillageVisiere(demiLarg + 0.011f, demiProf + 0.011f);
            vis.AddComponent<MeshRenderer>().sharedMaterial = FabriqueMateriau.Creer(couleur, 0f, 0.18f);
            vis.transform.SetParent(_tete, true);
        }

        /// <summary>
        /// Maillage d'une visière dans son repère (x à droite, y en haut,
        /// z vers l'avant) : bandeau de 3,5 cm et visière incurvée inclinée
        /// vers le bas. Faces visibles des deux côtés.
        /// </summary>
        private static Mesh MaillageVisiere(float a, float b)
        {
            var v = new System.Collections.Generic.List<Vector3>();
            var t = new System.Collections.Generic.List<int>();
            const int S = 40;

            // Bandeau : un anneau légèrement resserré vers le haut.
            int debut = v.Count;
            for (int j = 0; j <= 2; j++)
            {
                float k = j / 2f, serre = 1f - 0.04f * k;
                for (int i = 0; i <= S; i++)
                {
                    float th = 2f * Mathf.PI * i / S;
                    v.Add(new Vector3(a * serre * Mathf.Sin(th), 0.035f * k, b * serre * Mathf.Cos(th)));
                }
            }
            DeuxFaces(v, t, debut, 2, S);

            // Visière : de l'avant du bandeau jusqu'à 7,5 cm plus loin.
            debut = v.Count;
            const int SV = 16, RV = 4;
            for (int j = 0; j <= RV; j++)
            {
                float k = (float)j / RV;
                for (int i = 0; i <= SV; i++)
                {
                    float th = Mathf.Lerp(-1.2f, 1.2f, (float)i / SV);
                    float allonge = 0.075f * k * Mathf.Cos(th * 0.85f);
                    float x = (a + allonge * 0.55f) * Mathf.Sin(th);
                    float z = b * Mathf.Cos(th) + allonge;
                    // Inclinée vers le bas et légèrement bombée.
                    float y = 0.004f - 0.45f * allonge - 0.012f * k * Mathf.Abs(Mathf.Sin(th));
                    v.Add(new Vector3(x, y, z));
                }
            }
            DeuxFaces(v, t, debut, RV, SV);

            Mesh m = new Mesh();
            m.name = "Visiere";
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Hauteur du dessus de la basket, du talon (k = 0) au bout (k = 1).</summary>
        private static float ProfilBasket(float k)
        {
            float s = k * k * (3f - 2f * k);
            return Mathf.Lerp(0.080f, 0.042f, s) + 0.006f * Mathf.Sin(Mathf.PI * Mathf.Clamp01((k - 0.25f) / 0.5f));
        }

        /// <summary>
        /// Chausse le joueur de baskets (son modèle porte des talons ou des
        /// ballerines). Pour chaque pied, une basket basse est modelée sur
        /// l'empreinte du pied (largeur mesurée tranche par tranche, du talon
        /// au bout), avec une semelle plus large. Le pied d'origine est
        /// ramené à l'intérieur de la chaussure : le talon haut ou la
        /// ballerine ne dépassent plus. La basket suit l'os du pied.
        /// </summary>
        private void MettreBaskets(RetoucheMaillage ret, GameObject corps, Color dessus, Color semelle)
        {
            Material mDessus = FabriqueMateriau.Creer(dessus, 0f, 0.30f);
            Material mSemelle = FabriqueMateriau.Creer(semelle, 0f, 0.15f);
            const int N = 14;

            foreach (HumanBodyBones os in new[] { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot })
            {
                Transform pied = _anim.GetBoneTransform(os);
                if (pied == null) continue;
                Transform orteils = _anim.GetBoneTransform(os == HumanBodyBones.LeftFoot
                    ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);

                // Sommets du pied (os du pied et des orteils), position de repos.
                var refs = new System.Collections.Generic.List<Vector2Int>();
                var pts = new System.Collections.Generic.List<Vector3>();
                for (int r = 0; r < ret.rendus.Length; r++)
                {
                    if (ret.Nombre(r) == 0) continue;
                    bool[] marque = ret.OsSous(r, pied);
                    for (int v = 0; v < ret.Nombre(r); v++)
                    {
                        if (!ret.PortePar(r, v, marque)) continue;
                        refs.Add(new Vector2Int(r, v));
                        pts.Add(ret.Monde(r, v));
                    }
                }
                if (pts.Count < 30) continue;

                Vector3 haut = transform.up;
                Vector3 avant = orteils != null ? orteils.position - pied.position : transform.forward;
                avant = Vector3.ProjectOnPlane(avant, haut);
                if (avant.sqrMagnitude < 1e-6f) avant = transform.forward;
                avant.Normalize();
                Vector3 droite = Vector3.Cross(haut, avant);

                float sol = float.MaxValue;
                foreach (Vector3 p in pts) sol = Mathf.Min(sol, Vector3.Dot(p, haut));
                Vector3 origine = pied.position - haut * (Vector3.Dot(pied.position, haut) - sol);

                // Coordonnées locales : x sur le côté, y au-dessus du sol, z vers l'avant.
                Vector3[] loc = new Vector3[pts.Count];
                float uMin = float.MaxValue, uMax = float.MinValue;
                int bas = 0;
                for (int n = 0; n < pts.Count; n++)
                {
                    Vector3 d = pts[n] - origine;
                    loc[n] = new Vector3(Vector3.Dot(d, droite), Vector3.Dot(d, haut), Vector3.Dot(d, avant));
                    if (loc[n].y > 0.13f) continue;
                    uMin = Mathf.Min(uMin, loc[n].z); uMax = Mathf.Max(uMax, loc[n].z);
                    if (loc[n].y < 0.06f) bas++;
                }
                if (uMax <= uMin) continue;
                uMin -= 0.010f; uMax += 0.014f;
                float pas = (uMax - uMin) / N;
                float limiteH = bas > 20 ? 0.06f : 0.13f;   // empreinte : la partie basse du pied

                float[] cw = new float[N + 1], dw = new float[N + 1], hauteur = new float[N + 1], hSem = new float[N + 1];
                for (int i = 0; i <= N; i++)
                {
                    float uc = uMin + pas * i, xMin = float.MaxValue, xMax = float.MinValue;
                    foreach (Vector3 q in loc)
                    {
                        if (q.y > limiteH || Mathf.Abs(q.z - uc) > pas * 1.2f) continue;
                        xMin = Mathf.Min(xMin, q.x); xMax = Mathf.Max(xMax, q.x);
                    }
                    if (xMax < xMin)
                    {
                        // Bout ou talon sans sommet : on reprend la tranche voisine.
                        cw[i] = i > 0 ? cw[i - 1] : 0f; dw[i] = i > 0 ? dw[i - 1] : 0.01f;
                    }
                    else { cw[i] = 0.5f * (xMin + xMax); dw[i] = 0.5f * (xMax - xMin) + 0.007f; }
                }
                // Le talon a pu rester vide : on le recopie depuis l'avant.
                for (int i = N - 1; i >= 0; i--) if (dw[i] < 0.02f) { cw[i] = cw[i + 1]; dw[i] = dw[i + 1]; }
                for (int i = 0; i <= N; i++)
                {
                    float k = (float)i / N;
                    dw[i] *= 0.5f + 0.5f * Mathf.Sqrt(Mathf.Max(0.04f, 1f - Mathf.Pow(2f * k - 1f, 4f)));
                    hauteur[i] = ProfilBasket(k);
                    hSem[i] = 0.026f;
                }

                // Le pied d'origine est ramené dans le volume de la chaussure.
                for (int n = 0; n < loc.Length; n++)
                {
                    Vector3 q = loc[n];
                    if (q.y > 0.13f) continue;
                    float k = Mathf.Clamp01((q.z - uMin) / (pas * N));
                    int i = Mathf.Clamp(Mathf.RoundToInt(k * N), 0, N);
                    float pr = ProfilBasket(k);
                    if (q.y > pr + 0.015f) continue;
                    float x = cw[i] + Mathf.Clamp(q.x - cw[i], -(dw[i] - 0.008f), dw[i] - 0.008f);
                    float y = Mathf.Clamp(q.y, 0.008f, pr - 0.012f);
                    float z = Mathf.Clamp(q.z, uMin + 0.010f, uMax - 0.012f);
                    ret.Placer(refs[n].x, refs[n].y, origine + droite * x + haut * y + avant * z);
                }

                GameObject chaussure = new GameObject(os == HumanBodyBones.LeftFoot ? "BasketGauche" : "BasketDroite");
                chaussure.layer = corps.layer;
                chaussure.transform.SetPositionAndRotation(origine, Quaternion.LookRotation(avant, haut));
                chaussure.AddComponent<MeshFilter>().sharedMesh = MaillageBasket(uMin, pas, cw, dw, hauteur, 1f, -0.001f);
                chaussure.AddComponent<MeshRenderer>().sharedMaterial = mDessus;

                // Semelle : un peu plus large et plus longue que le dessus.
                GameObject sem = new GameObject("Semelle");
                sem.layer = corps.layer;
                sem.transform.SetParent(chaussure.transform, false);
                sem.AddComponent<MeshFilter>().sharedMesh =
                    MaillageBasket(uMin - 0.004f, pas + 0.008f / N, cw, dw, hSem, 1.07f, -0.003f);
                sem.AddComponent<MeshRenderer>().sharedMaterial = mSemelle;

                chaussure.transform.SetParent(pied, true);
            }
        }

        // Rayon d'une jambe nue (en fraction de la taille), selon la hauteur
        // (fraction de la taille) : cheville fine, mollet, genou, cuisse.
        // Mesuré sur les jambes nues des modèles (Léo, Mina).
        private static readonly float[] JambeZ = { 0.04f, 0.08f, 0.10f, 0.14f, 0.18f, 0.22f, 0.26f, 0.30f, 0.34f, 0.38f, 0.42f, 0.48f };
        private static readonly float[] JambeR = { 0.030f, 0.025f, 0.023f, 0.0275f, 0.0325f, 0.036f, 0.033f, 0.036f, 0.046f, 0.050f, 0.054f, 0.060f };

        private static float RayonJambe(float z)
        {
            if (z <= JambeZ[0]) return JambeR[0];
            for (int i = 1; i < JambeZ.Length; i++)
            {
                if (z <= JambeZ[i])
                    return Mathf.Lerp(JambeR[i - 1], JambeR[i], (z - JambeZ[i - 1]) / (JambeZ[i] - JambeZ[i - 1]));
            }
            return JambeR[JambeR.Length - 1];
        }

        /// <summary>
        /// Le modèle porte un pantalon long : sous l'ourlet du short (hauteur
        /// en fraction de la taille), chaque jambe de pantalon est ramenée à
        /// la forme d'une jambe nue (cheville, mollet un peu bombé vers
        /// l'arrière, genou). Le bas du pantalon rentre dans la chaussure.
        /// </summary>
        private void AffinerJambes(RetoucheMaillage ret, float ourlet)
        {
            Vector3 haut = transform.up, avant = transform.forward, droite = transform.right;

            // Taille du modèle.
            float sol = float.MaxValue, sommet = float.MinValue;
            for (int r = 0; r < ret.rendus.Length; r++)
            {
                for (int v = 0; v < ret.Nombre(r); v++)
                {
                    float h = Vector3.Dot(ret.Monde(r, v), haut);
                    sol = Mathf.Min(sol, h); sommet = Mathf.Max(sommet, h);
                }
            }
            float H = sommet - sol;
            if (H < 0.5f) return;
            const float zBas = 0.035f;
            const int NB = 40;

            foreach (HumanBodyBones c in new[] { HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg })
            {
                Transform cuisse = _anim.GetBoneTransform(c);
                Transform pied = _anim.GetBoneTransform(c == HumanBodyBones.LeftUpperLeg
                    ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
                if (cuisse == null) continue;

                // Sommets de la jambe (sans le pied) sous l'ourlet.
                var refs = new System.Collections.Generic.List<Vector2Int>();
                var loc = new System.Collections.Generic.List<Vector3>();   // x côté, y avant, z hauteur/H
                for (int r = 0; r < ret.rendus.Length; r++)
                {
                    if (ret.Nombre(r) == 0) continue;
                    bool[] marque = ret.OsSous(r, cuisse, pied);
                    for (int v = 0; v < ret.Nombre(r); v++)
                    {
                        if (!ret.PortePar(r, v, marque)) continue;
                        Vector3 p = ret.Monde(r, v);
                        float z = (Vector3.Dot(p, haut) - sol) / H;
                        if (z <= zBas || z >= ourlet) continue;
                        refs.Add(new Vector2Int(r, v));
                        loc.Add(new Vector3(Vector3.Dot(p, droite), Vector3.Dot(p, avant), z));
                    }
                }
                if (loc.Count < 20) continue;

                // Axe et rayon du pantalon, tranche par tranche.
                int[] tranche = new int[loc.Count];
                for (int n = 0; n < loc.Count; n++)
                    tranche[n] = Mathf.Clamp((int)((loc[n].z - zBas) / (ourlet - zBas) * NB), 0, NB - 1);
                Vector2[] centre = new Vector2[NB];
                float[] rayon = new float[NB];
                bool[] connu = new bool[NB];
                var distances = new System.Collections.Generic.List<float>();
                for (int b = 0; b < NB; b++)
                {
                    Vector2 somme = Vector2.zero; int compte = 0;
                    for (int n = 0; n < loc.Count; n++)
                    {
                        if (Mathf.Abs(tranche[n] - b) > 1) continue;
                        somme += new Vector2(loc[n].x, loc[n].y); compte++;
                    }
                    if (compte < 4) continue;
                    centre[b] = somme / compte;
                    distances.Clear();
                    for (int n = 0; n < loc.Count; n++)
                    {
                        if (Mathf.Abs(tranche[n] - b) > 1) continue;
                        distances.Add((new Vector2(loc[n].x, loc[n].y) - centre[b]).magnitude);
                    }
                    distances.Sort();
                    rayon[b] = distances[Mathf.Min(distances.Count - 1, (int)(0.9f * distances.Count))];
                    connu[b] = true;
                }
                // Tranches sans sommet : interpolées entre les voisines connues.
                for (int b = 0; b < NB; b++)
                {
                    if (connu[b]) continue;
                    int g = b - 1, d = b + 1;
                    while (g >= 0 && !connu[g]) g--;
                    while (d < NB && !connu[d]) d++;
                    if (g < 0 && d >= NB) break;
                    if (g < 0) { centre[b] = centre[d]; rayon[b] = rayon[d]; }
                    else if (d >= NB) { centre[b] = centre[g]; rayon[b] = rayon[g]; }
                    else
                    {
                        float t = (float)(b - g) / (d - g);
                        centre[b] = Vector2.Lerp(centre[g], centre[d], t);
                        rayon[b] = Mathf.Lerp(rayon[g], rayon[d], t);
                    }
                }

                for (int n = 0; n < loc.Count; n++)
                {
                    int b = tranche[n];
                    if (rayon[b] <= 1e-4f) continue;
                    Vector2 ecart = new Vector2(loc[n].x, loc[n].y) - centre[b];
                    float dist = ecart.magnitude;
                    if (dist < 1e-5f) continue;
                    float arriere = Mathf.Max(0f, -ecart.y / dist);           // mollet bombé vers l'arrière
                    float cible = RayonJambe(loc[n].z) * H * (1f + 0.12f * arriere);
                    float f = Mathf.Min(1f, cible / rayon[b]);
                    f = Mathf.Lerp(1f, f, Mathf.Clamp01((ourlet - loc[n].z) / 0.015f));   // fondu sous l'ourlet
                    Vector2 q = centre[b] + ecart * f;
                    ret.Placer(refs[n].x, refs[n].y,
                               droite * q.x + avant * q.y + haut * (sol + loc[n].z * H));
                }
            }
        }

        /// <summary>
        /// Haut de Mina : retire la lanière nouée à la taille (petite pièce
        /// séparée du maillage, repliée sur un point) et lisse le pli de la
        /// taille qui marquait une ceinture.
        /// </summary>
        private void RetirerCeinture(RetoucheMaillage ret)
        {
            Vector3 haut = transform.up;
            for (int r = 0; r < ret.rendus.Length; r++)
            {
                int n = ret.Nombre(r);
                if (n == 0) continue;
                Vector3[] monde = new Vector3[n];
                float sol = float.MaxValue, sommet = float.MinValue;
                for (int v = 0; v < n; v++)
                {
                    monde[v] = ret.Monde(r, v);
                    float h = Vector3.Dot(monde[v], haut);
                    sol = Mathf.Min(sol, h); sommet = Mathf.Max(sommet, h);
                }
                float H = sommet - sol;
                if (H < 0.5f) continue;

                // Sommets soudés par position (Unity dédouble les sommets aux coutures).
                var cle = new System.Collections.Generic.Dictionary<Vector3Int, int>();
                int[] soude = new int[n];
                var representant = new System.Collections.Generic.List<int>();
                for (int v = 0; v < n; v++)
                {
                    Vector3 p = monde[v] * 5000f;   // grille de 0,2 mm
                    Vector3Int k = new Vector3Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.y), Mathf.RoundToInt(p.z));
                    int id;
                    if (!cle.TryGetValue(k, out id)) { id = representant.Count; cle[k] = id; representant.Add(v); }
                    soude[v] = id;
                }
                int m = representant.Count;
                int[] parent = new int[m];
                for (int i = 0; i < m; i++) parent[i] = i;
                System.Func<int, int> racine = null;
                racine = e => { while (parent[e] != e) { parent[e] = parent[parent[e]]; e = parent[e]; } return e; };
                var voisins = new System.Collections.Generic.List<int>[m];
                for (int i = 0; i < m; i++) voisins[i] = new System.Collections.Generic.List<int>();
                Mesh copie = ret.copies[r];
                for (int sm = 0; sm < copie.subMeshCount; sm++)
                {
                    int[] t = copie.GetTriangles(sm);
                    for (int i = 0; i + 2 < t.Length; i += 3)
                    {
                        int a = soude[t[i]], b = soude[t[i + 1]], c = soude[t[i + 2]];
                        parent[racine(b)] = racine(a); parent[racine(c)] = racine(a);
                        voisins[a].Add(b); voisins[a].Add(c);
                        voisins[b].Add(a); voisins[b].Add(c);
                        voisins[c].Add(a); voisins[c].Add(b);
                    }
                }

                // 1. Lanière : petite pièce isolée, entièrement à hauteur de taille.
                var pieces = new System.Collections.Generic.Dictionary<int, System.Collections.Generic.List<int>>();
                for (int i = 0; i < m; i++)
                {
                    int ra = racine(i);
                    System.Collections.Generic.List<int> l;
                    if (!pieces.TryGetValue(ra, out l)) { l = new System.Collections.Generic.List<int>(); pieces[ra] = l; }
                    l.Add(i);
                }
                bool[] retire = new bool[m];
                foreach (var piece in pieces.Values)
                {
                    if (piece.Count >= 100) continue;
                    bool taille = true;
                    foreach (int i in piece)
                    {
                        float z = (Vector3.Dot(monde[representant[i]], haut) - sol) / H;
                        if (z < 0.50f || z > 0.65f) { taille = false; break; }
                    }
                    if (!taille) continue;
                    foreach (int i in piece) retire[i] = true;
                }

                // 2. Lissage du pli de la taille (fondu aux bords de la zone).
                Vector3[] pos = new Vector3[m];
                for (int i = 0; i < m; i++) pos[i] = monde[representant[i]];
                float[] zi = new float[m];
                for (int i = 0; i < m; i++) zi[i] = (Vector3.Dot(pos[i], haut) - sol) / H;
                const float z0 = 0.50f, z1 = 0.63f;
                for (int iter = 0; iter < 10; iter++)
                {
                    Vector3[] suivant = (Vector3[])pos.Clone();
                    for (int i = 0; i < m; i++)
                    {
                        if (retire[i] || zi[i] <= z0 || zi[i] >= z1 || voisins[i].Count == 0) continue;
                        float w = Mathf.Clamp01(Mathf.Min(zi[i] - z0, z1 - zi[i]) / 0.02f);
                        Vector3 moy = Vector3.zero;
                        foreach (int j in voisins[i]) moy += pos[j];
                        moy /= voisins[i].Count;
                        suivant[i] = pos[i] + 0.5f * w * (moy - pos[i]);
                    }
                    pos = suivant;
                }

                for (int v = 0; v < n; v++)
                {
                    int i = soude[v];
                    if (retire[i])
                    {
                        // Replié sur un point caché dans le buste : triangles invisibles.
                        int ra = racine(i);
                        ret.Placer(r, v, monde[representant[ra]]);
                    }
                    else if (zi[i] > z0 && zi[i] < z1) ret.Placer(r, v, pos[i]);
                }
            }
        }

        /// <summary>
        /// Volume d'une basket : une suite de sections arrondies (fond plat)
        /// du talon au bout, fermées aux deux extrémités. Repère : x sur le
        /// côté, y vers le haut depuis le sol, z vers l'avant.
        /// </summary>
        private static Mesh MaillageBasket(float u0, float pas, float[] centreW, float[] demiW,
                                           float[] hauteur, float elargir, float bas)
        {
            var v = new System.Collections.Generic.List<Vector3>();
            var t = new System.Collections.Generic.List<int>();
            const int K = 20;
            int N = centreW.Length - 1;
            for (int i = 0; i <= N; i++)
            {
                for (int j = 0; j <= K; j++)
                {
                    float a = 2f * Mathf.PI * j / K;
                    float c = Mathf.Cos(a), s = Mathf.Sin(a);
                    // Superellipse : côtés droits, angles arrondis, fond plat.
                    float x = Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 0.45f);
                    float y = Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 0.45f);
                    float h = hauteur[i] - bas;
                    v.Add(new Vector3(centreW[i] + demiW[i] * elargir * x, bas + 0.5f * h * (1f + y),
                                      u0 + pas * i));
                }
            }
            DeuxFaces(v, t, 0, N, K);
            // Fermeture du talon et du bout.
            foreach (int i in new[] { 0, N })
            {
                int c0 = v.Count;
                v.Add(new Vector3(centreW[i], bas + 0.5f * (hauteur[i] - bas), u0 + pas * i));
                for (int j = 0; j < K; j++)
                {
                    int p = i * (K + 1) + j;
                    t.Add(c0); t.Add(p); t.Add(p + 1);
                    t.Add(c0); t.Add(p + 1); t.Add(p);
                }
            }
            Mesh m = new Mesh();
            m.name = "Basket";
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Triangule une grille (lignes x colonnes) recto, puis une copie verso.</summary>
        private static void DeuxFaces(System.Collections.Generic.List<Vector3> v,
                                      System.Collections.Generic.List<int> t, int debut, int lignes, int colonnes)
        {
            int n = (lignes + 1) * (colonnes + 1);
            for (int i = 0; i < n; i++) v.Add(v[debut + i]);   // copie pour la face verso
            for (int j = 0; j < lignes; j++)
            {
                for (int i = 0; i < colonnes; i++)
                {
                    int p = debut + j * (colonnes + 1) + i, q = p + colonnes + 1;
                    t.Add(p); t.Add(q); t.Add(p + 1);
                    t.Add(p + 1); t.Add(q); t.Add(q + 1);
                    t.Add(p + n); t.Add(p + 1 + n); t.Add(q + n);
                    t.Add(p + 1 + n); t.Add(q + 1 + n); t.Add(q + n);
                }
            }
        }

        /// <summary>Une chaise au bord de l'aire de jeu, avec une serviette pliée dessus.</summary>
        private void ConstruireChaise()
        {
            if (raquette == null) return;
            float s = ConfigJeu.Signe(raquette.cote);
            if (_chaise == null)
            {
                _chaise = new GameObject(raquette.cote == 0 ? "ChaiseGauche" : "ChaiseDroite");
                Material bois = FabriqueMateriau.Creer(new Color(0.16f, 0.17f, 0.20f), 0.6f, 0.5f);
                Piece("Assise", new Vector3(0f, 0.45f, 0f), new Vector3(0.42f, 0.035f, 0.40f), bois);
                Piece("Dossier", new Vector3(0f, 0.70f, 0.19f), new Vector3(0.42f, 0.42f, 0.03f), bois);
                for (int i = 0; i < 4; i++)
                {
                    float x = (i % 2 == 0 ? -1f : 1f) * 0.18f, z = (i < 2 ? -1f : 1f) * 0.17f;
                    Piece("Pied", new Vector3(x, 0.225f, z), new Vector3(0.03f, 0.45f, 0.03f), bois);
                }
                _serviettePliee = Piece("ServiettePliee", new Vector3(0f, 0.49f, -0.02f),
                                        new Vector3(0.26f, 0.05f, 0.24f), null).transform;
                _servietteMain = Piece("ServietteMain", Vector3.zero, new Vector3(0.20f, 0.32f, 0.035f), null).transform;
            }
            // Fond de l'aire de jeu, à côté du bout de table : visible depuis la caméra.
            _chaise.transform.position = new Vector3(s * 2.70f, 0f, 1.45f);
            _chaise.transform.rotation = Quaternion.identity;
            // Serviette éponge aux couleurs du joueur (une serviette blanche et plate faisait « feuille de papier »).
            Material tissu = FabriqueMateriau.Creer(Color.Lerp(_couleur, Color.white, 0.35f), 0f, 0.02f);
            _serviettePliee.GetComponent<MeshRenderer>().sharedMaterial = tissu;
            _servietteMain.GetComponent<MeshRenderer>().sharedMaterial = tissu;
            _serviettePliee.gameObject.SetActive(true);
            _servietteMain.gameObject.SetActive(false);
        }

        private GameObject Piece(string nom, Vector3 position, Vector3 taille, Material m)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = nom;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(_chaise.transform, false);
            go.transform.localPosition = position;
            go.transform.localScale = taille;
            if (m != null) go.GetComponent<MeshRenderer>().sharedMaterial = m;
            return go;
        }

        private void OnDestroy()
        {
            if (_chaise != null) Destroy(_chaise);
        }

        /// <summary>Le numéro du personnage quand on le choisit : danse sous le projecteur.</summary>
        public void Spectacle(float duree = 3.4f)
        {
            Jouer(Random.value < 0.5f ? "Danse" : "Danse2", duree);
            _spectacle = duree;
        }

        // ------------------------------------------------------------------
        // Animation
        // ------------------------------------------------------------------

        private void Update()
        {
            if (!_pret || raquette == null) return;

            float dt = Time.deltaTime;
            float s = ConfigJeu.Signe(raquette.cote);
            Vector3 p = raquette.transform.position;

            if (_retour > 0f && !EnPause)
            {
                _retour -= dt;
                if (_retour <= 0f) _anim.CrossFadeInFixedTime("Attente", 0.4f);
            }

            // Il se tient derrière sa raquette, décalé pour la tenir de la main droite.
            // (La droite d'un joueur tourné vers le filet est du côté z = s.)
            float recul = Mathf.Max(Mathf.Abs(p.x) + 0.36f, ConfigJeu.DEMI_LONGUEUR + 0.30f);
            Vector3 voulue = new Vector3(s * recul, 0f, p.z - s * 0.40f);
            if (_position == Vector3.zero) _position = voulue;
            Vector3 avant = _position;

            // Le joueur regarde la table ; sur l'écran de sélection, il se tourne vers la caméra.
            Vector3 face = presentation ? new Vector3(-s * 0.35f, 0f, -1f).normalized : new Vector3(-s, 0f, 0f);

            if (EnPause && !presentation)
            {
                float t0 = _pause;
                _pause += dt;
                float t = _pause;
                if (!_directe)
                {
                    if (t0 < P_ALLER && t >= P_ALLER) _anim.CrossFadeInFixedTime("Respire", 0.4f);
                    if (t0 < P_ESSUIE && t >= P_ESSUIE) PrendreServiette(true);
                    if (t0 < P_RETOUR && t >= P_RETOUR) PrendreServiette(false);
                }
                else if (t0 < P_RETOUR && t >= P_RETOUR) _anim.CrossFadeInFixedTime("Attente", 0.3f);

                // Où aller : la chaise pendant la serviette, la table sinon
                // (ou l'autre côté de la table quand on change de côté).
                bool versChaise = !_directe && t >= P_ALLER && t < P_RETOUR;
                Vector3 cible = versChaise ? PlaceChaise() : voulue;
                if (_directe && t < P_RETOUR) cible = _position;
                if (_changerCote && t >= P_RETOUR && _chemin != null)
                {
                    cible = _chemin[_etape];
                    if ((cible - _position).magnitude < 0.03f && _etape < _chemin.Length - 1) cible = _chemin[++_etape];
                }
                if (t >= P_ALLER)
                {
                    // Marche à 1,5 m/s (et non plus le glissement rapide du jeu).
                    _position = Vector3.MoveTowards(_position, cible, dt * 1.5f);
                    Vector3 chemin = cible - _position;
                    chemin.y = 0f;
                    if (chemin.magnitude > 0.08f) face = chemin.normalized;            // il regarde où il va
                    else if (versChaise) face = new Vector3(0.25f, 0f, -1f).normalized; // face au public, serviette à gauche
                }
                _poidsServiette = Mathf.MoveTowards(_poidsServiette,
                    !_directe && t >= P_PRENDRE && t < P_RETOUR + 0.2f ? 1f : 0f, dt * 3f);

                if (_changerCote)
                {
                    // Arrivé de l'autre côté (ou bloqué trop longtemps) : il s'arrête face à la table.
                    bool fini = _etape == _chemin.Length - 1 && (_chemin[_etape] - _position).magnitude < 0.03f;
                    if (fini || t > DUREE_PAUSE + 12f)
                    {
                        _position = _chemin[_chemin.Length - 1];
                        _arrive = true;
                        _pause = -1f;
                        _poidsServiette = 0f;
                        PrendreServiette(false);
                        _retour = 0f;
                        _anim.CrossFadeInFixedTime("Attente", 0.5f);
                    }
                }
                else if (t >= DUREE_PAUSE || (t > P_RETOUR && (cible - _position).magnitude < 0.03f && t >= DUREE_PAUSE - 0.5f))
                {
                    _pause = -1f;
                    _poidsServiette = 0f;
                    PrendreServiette(false);
                    _retour = 0f;
                    _anim.CrossFadeInFixedTime("Attente", 0.5f);
                }
            }
            else if (_arrive)
            {
                // De l'autre côté, il attend l'échange des côtés, tourné vers la table.
                face = new Vector3(s, 0f, 0f);
            }
            else
            {
                _position = Vector3.Lerp(_position, voulue, 1f - Mathf.Exp(-dt * 9f));
            }

            Quaternion orientation = Quaternion.LookRotation(face, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, orientation, 1f - Mathf.Exp(-dt * 6f));
            float vitesse = dt > 0f ? (_position - avant).magnitude / dt : 0f;
            _vitesse = Mathf.Lerp(_vitesse, vitesse, 0.2f);
            _pas += dt * (5f + _vitesse * 5f);
            transform.position = _position;

            // Jambes fléchies en position d'attente, droites pendant les réactions.
            bool detendu = presentation || _retour > 0f || EnPause || _arrive;
            _marche = Mathf.MoveTowards(_marche, EnPause && _vitesse > 0.3f ? 1f : 0f, dt * 5f);
            _flexion = Mathf.MoveTowards(_flexion, detendu ? 0f : 1f, dt * 3f);

            // Le projecteur et l'anneau s'embrasent pendant le show.
            _spectacle = Mathf.MoveTowards(_spectacle, 0f, dt);
            float eclat = Mathf.Clamp01(_spectacle / 0.8f);
            if (_projecteur != null)
            {
                // Projecteur doux et stable : à 18 et clignotant, il éblouissait.
                _projecteur.intensity = eclat * (4.5f + 0.5f * Mathf.Sin(Time.time * 2.5f));
            }
            if (_matAnneau != null)
            {
                FabriqueMateriau.RegleLueur(_matAnneau, _couleur, 0.9f + eclat * 0.8f);
            }
        }

        // ------------------------------------------------------------------
        // Raquette en main
        // ------------------------------------------------------------------

        private static Transform Chercher(Transform racine, string nom)
        {
            foreach (Transform t in racine.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == nom) return t;
            }
            return null;
        }

        private bool TrouverSquelette(Transform corps)
        {
            _brasD = _anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            _avantBrasD = _anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
            _mainD = _anim.GetBoneTransform(HumanBodyBones.RightHand);
            _brasG = _anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            _avantBrasG = _anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            _mainG = _anim.GetBoneTransform(HumanBodyBones.LeftHand);
            if (_brasD == null || _avantBrasD == null || _mainD == null) return false;

            // Doigts de la main droite : 0 pouce, 1 index, 2 majeur, 3 annulaire, 4 auriculaire.
            for (int d = 0; d < 5; d++)
            {
                for (int k = 0; k < 3; k++)
                {
                    string nom = "Bip01 R Finger" + d + (k == 0 ? "" : k.ToString());
                    Transform t = Chercher(_mainD, nom);
                    if (t == null) return false;
                    _doigts[d, k] = t;
                    _doigtsRepos[d, k] = t.localRotation;
                }
            }
            return true;
        }

        /// <summary>Repère de la paume droite : sens des doigts, travers (auriculaire vers index), sortie de paume.</summary>
        private void Paume(out Vector3 doigts, out Vector3 travers, out Vector3 paume)
        {
            Vector3 h = _mainD.position;
            doigts = (_doigts[2, 0].position - h).normalized;
            travers = (_doigts[1, 0].position - _doigts[4, 0].position).normalized;
            paume = Vector3.Cross(doigts, travers).normalized;
            travers = Vector3.Cross(paume, doigts).normalized;
        }

        /// <summary>
        /// Calcule, une fois pour toutes, où se trouve la raquette dans le
        /// repère de la main : le manche traverse le poing en biais (prise
        /// « poignée de main »), la palette sort du côté du pouce, à plat
        /// dans le prolongement de la paume.
        /// </summary>
        private void MesurerPrise()
        {
            Vector3 doigts, travers, paume;
            Paume(out doigts, out travers, out paume);
            Vector3 jointures = (_doigts[1, 0].position + _doigts[4, 0].position) * 0.5f;

            Vector3 axe = (travers + doigts * 0.45f).normalized;          // du manche vers la palette
            Vector3 normale = Vector3.Cross(axe, Vector3.Cross(paume, axe)).normalized;
            Vector3 poing = jointures + paume * 0.026f - doigts * 0.012f;  // centre du poing fermé
            Vector3 centre = poing + axe * (ConfigJeu.RAYON_RAQUETTE + Raquette.DEMI_MANCHE - 0.012f);
            Quaternion rotation = Quaternion.LookRotation(Vector3.Cross(normale, axe), axe);

            _priseCentre = _mainD.InverseTransformPoint(centre);
            _priseRotation = Quaternion.Inverse(_mainD.rotation) * rotation;
        }

        /// <summary>Orientation voulue de la raquette en jeu : coup droit, palette vers le filet.</summary>
        private Quaternion OrientationRaquette()
        {
            Vector3 avant = transform.forward, droite = transform.right, haut = Vector3.up;
            Vector3 axe = (avant * 0.30f + droite * 0.50f + haut * 0.80f).normalized;
            Vector3 normale = (avant - axe * Vector3.Dot(avant, axe)).normalized;
            Quaternion q = Quaternion.LookRotation(Vector3.Cross(normale, axe), axe);
            // À la frappe, la raquette balaie de la droite vers l'avant et se referme.
            float coup = Mathf.Sin(raquette.Elan * Mathf.PI);
            return Quaternion.AngleAxis(-48f * coup, haut) * Quaternion.AngleAxis(14f * coup, droite) * q;
        }

        /// <summary>Cinématique inverse à deux os : amène le bout (c) sur la cible, coude vers le repère.</summary>
        private static void Resoudre(Transform a, Transform b, Transform c, Vector3 cible, Vector3 repere)
        {
            float lab = (b.position - a.position).magnitude;
            float lcb = (c.position - b.position).magnitude;
            Vector3 at = cible - a.position;
            float lat = Mathf.Clamp(at.magnitude, 0.05f, (lab + lcb) * 0.999f);

            // 1. Pli du coude (loi des cosinus).
            Vector3 ba = a.position - b.position, bc = c.position - b.position;
            float actuel = Vector3.Angle(ba, bc);
            float voulu = Mathf.Acos(Mathf.Clamp((lab * lab + lcb * lcb - lat * lat) / (2f * lab * lcb), -1f, 1f))
                          * Mathf.Rad2Deg;
            Vector3 axe = Vector3.Cross(ba, bc);
            if (axe.sqrMagnitude < 1e-8f) axe = Vector3.Cross(ba, repere - b.position);
            b.rotation = Quaternion.AngleAxis(voulu - actuel, axe.normalized) * b.rotation;

            // 2. Le bras vise la cible.
            a.rotation = Quaternion.FromToRotation(c.position - a.position, at) * a.rotation;

            // 3. Le coude tourne autour de l'axe épaule-main, vers le repère.
            Vector3 n = at.normalized;
            Vector3 e = Vector3.ProjectOnPlane(b.position - a.position, n);
            Vector3 r = Vector3.ProjectOnPlane(repere - a.position, n);
            if (e.sqrMagnitude > 1e-6f && r.sqrMagnitude > 1e-6f)
            {
                a.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(e, r, n), n) * a.rotation;
            }
        }

        /// <summary>Referme les doigts de la main droite sur le manche.</summary>
        private void FermerDoigts()
        {
            for (int d = 0; d < 5; d++)
            {
                for (int k = 0; k < 3; k++) _doigts[d, k].localRotation = _doigtsRepos[d, k];
            }
            Vector3 doigts, travers, paume;
            Paume(out doigts, out travers, out paume);

            for (int d = 1; d < 5; d++)
            {
                // L'index reste un peu plus allongé, le long de la palette.
                float[] angles = d == 1 ? ANGLES_INDEX : ANGLES_DOIGTS;
                Vector3 sens = (_doigts[d, 1].position - _doigts[d, 0].position).normalized;
                Vector3 charniere = Vector3.Cross(sens, paume).normalized;
                for (int k = 0; k < 3; k++)
                {
                    _doigts[d, k].rotation = Quaternion.AngleAxis(angles[k], charniere) * _doigts[d, k].rotation;
                }
            }
            // Le pouce se rabat sur l'autre face du manche.
            Vector3 sensPouce = (_doigts[0, 1].position - _doigts[0, 0].position).normalized;
            Vector3 versManche = (paume * 0.8f + doigts * 0.6f).normalized;
            Vector3 axePouce = Vector3.Cross(sensPouce, versManche).normalized;
            _doigts[0, 0].rotation = Quaternion.AngleAxis(28f, axePouce) * _doigts[0, 0].rotation;
            _doigts[0, 1].rotation = Quaternion.AngleAxis(18f, axePouce) * _doigts[0, 1].rotation;
            _doigts[0, 2].rotation = Quaternion.AngleAxis(22f, axePouce) * _doigts[0, 2].rotation;
        }

        private static readonly float[] ANGLES_DOIGTS = { 62f, 78f, 42f };
        private static readonly float[] ANGLES_INDEX = { 48f, 66f, 36f };

        /// <summary>La serviette passe de la chaise à la main gauche, ou revient sur la chaise.</summary>
        private void PrendreServiette(bool enMain)
        {
            _servietteEnMain = enMain;
            if (_serviettePliee != null) _serviettePliee.gameObject.SetActive(!enMain);
            if (_servietteMain != null) _servietteMain.gameObject.SetActive(enMain);
        }

        /// <summary>
        /// Bras gauche de la pause : il va chercher la serviette sur la
        /// chaise, puis l'essuie sur le front et les joues (petits cercles).
        /// </summary>
        private void BrasServiette()
        {
            if (_poidsServiette <= 0.001f || _brasG == null || _avantBrasG == null || _mainG == null) return;
            Vector3 avant = transform.forward, droite = transform.right, haut = Vector3.up;
            float t = _pause;

            Vector3 cible;
            if ((t < P_ESSUIE || t >= P_REPOSE) && _serviettePliee != null)
            {
                cible = _serviettePliee.position + haut * 0.06f;          // la main se pose sur la serviette
            }
            else
            {
                Vector3 visage = _tete != null ? _tete.position : transform.position + haut * 1.6f;
                float w = (t - P_ESSUIE) * Mathf.PI * 2f * 1.3f;          // 1,3 aller-retour par seconde
                cible = visage + avant * 0.13f + droite * (0.06f * Mathf.Sin(w))
                        + haut * (0.02f + 0.035f * Mathf.Sin(w * 0.5f));
            }
            Vector3 coude = _brasG.position - droite * 0.35f - haut * 0.25f + avant * 0.05f;

            Quaternion g0 = _brasG.rotation, h0 = _avantBrasG.rotation, m0 = _mainG.rotation;
            Resoudre(_brasG, _avantBrasG, _mainG, cible, coude);
            float p = Mathf.SmoothStep(0f, 1f, _poidsServiette);
            _brasG.rotation = Quaternion.Slerp(g0, _brasG.rotation, p);
            _avantBrasG.rotation = Quaternion.Slerp(h0, _avantBrasG.rotation, p);
            _mainG.rotation = m0;

            // La serviette pend de la main, face au visage pendant l'essuyage.
            if (_servietteEnMain && _servietteMain != null)
            {
                _servietteMain.position = _mainG.position - haut * 0.10f + avant * 0.04f;
                _servietteMain.rotation = Quaternion.LookRotation(-avant, haut) *
                                          Quaternion.AngleAxis(8f * Mathf.Sin(Time.time * 5f), Vector3.forward);
            }
        }

        /// <summary>
        /// Après l'animation : le bras droit amène la raquette sur la balle,
        /// les doigts se referment, et la raquette est posée dans la main.
        /// </summary>
        private void LateUpdate()
        {
            if (!_pret || raquette == null || raquette.Visuel == null) return;

            // En jeu, le bras est guidé ; pendant les réactions et la
            // présentation, il suit l'animation, raquette toujours en main.
            bool guide = !presentation && _retour <= 0f && !EnPause && !_arrive;
            _poidsBras = Mathf.MoveTowards(_poidsBras, guide ? 1f : 0f, Time.deltaTime * 4f);

            if (_poidsBras > 0.001f)
            {
                Vector3 avant = transform.forward, droite = transform.right, haut = Vector3.up;

                Quaternion e0 = _brasD.rotation, a0 = _avantBrasD.rotation, m0 = _mainD.rotation;
                Quaternion mainVoulue = OrientationRaquette() * Quaternion.Inverse(_priseRotation);
                Vector3 decalage = mainVoulue * Vector3.Scale(_priseCentre, _mainD.lossyScale);
                Vector3 cibleMain = raquette.transform.position - decalage;
                Vector3 coude = _brasD.position + droite * 0.30f - haut * 0.45f - avant * 0.20f;
                Resoudre(_brasD, _avantBrasD, _mainD, cibleMain, coude);
                Quaternion e1 = _brasD.rotation, a1 = _avantBrasD.rotation;
                _brasD.rotation = Quaternion.Slerp(e0, e1, _poidsBras);
                _avantBrasD.rotation = Quaternion.Slerp(a0, a1, _poidsBras);
                _mainD.rotation = Quaternion.Slerp(m0, mainVoulue, _poidsBras);

                // Bras gauche : avant-bras relevé devant le corps, pour l'équilibre.
                if (_brasG != null && _avantBrasG != null && _mainG != null)
                {
                    Quaternion g0 = _brasG.rotation, h0 = _avantBrasG.rotation;
                    Vector3 cibleG = _brasG.position + avant * 0.30f - haut * 0.30f - droite * 0.02f;
                    Vector3 coudeG = _brasG.position - droite * 0.30f - haut * 0.45f - avant * 0.20f;
                    Resoudre(_brasG, _avantBrasG, _mainG, cibleG, coudeG);
                    Quaternion g1 = _brasG.rotation, h1 = _avantBrasG.rotation;
                    float w = _poidsBras * 0.9f;
                    _brasG.rotation = Quaternion.Slerp(g0, g1, w);
                    _avantBrasG.rotation = Quaternion.Slerp(h0, h1, w);
                }
            }

            BrasServiette();
            FermerDoigts();

            Transform visuel = raquette.Visuel;
            visuel.position = _mainD.TransformPoint(_priseCentre);
            visuel.rotation = _mainD.rotation * _priseRotation;
        }

        /// <summary>Appelé par l'Animator : posture de garde et regard.</summary>
        public void CalculerIK()
        {
            if (!_pret || raquette == null) return;

            Vector3 p = raquette.transform.position;

            // Position de garde : pieds écartés et au sol, bassin d'autant plus
            // bas que la balle est basse, buste penché vers la table. (La main
            // et la raquette sont réglées après l'animation, dans LateUpdate.)
            if (_marche > 0.01f)
            {
                // Pendant la pause : de vrais pas (pieds levés en alternance), sans flexion.
                float leve = 0.09f;
                Pied(AvatarIKGoal.LeftFoot, Mathf.Max(0f, Mathf.Sin(_pas)) * leve, 0f, _marche);
                Pied(AvatarIKGoal.RightFoot, Mathf.Max(0f, -Mathf.Sin(_pas)) * leve, 0f, _marche);
            }
            else if (_flexion > 0.01f)
            {
                float marche = Mathf.Clamp01(_vitesse / 1.0f) * 0.07f;
                Pied(AvatarIKGoal.LeftFoot, Mathf.Max(0f, Mathf.Sin(_pas)) * marche, -0.13f, _flexion);
                Pied(AvatarIKGoal.RightFoot, Mathf.Max(0f, -Mathf.Sin(_pas)) * marche, 0.13f, _flexion);
            }
            if (_flexion > 0.01f)
            {
                float bas = Mathf.Lerp(0.10f, 0.27f, Mathf.InverseLerp(1.20f, 0.78f, p.y));
                _anim.bodyPosition += (Vector3.down * bas + transform.forward * 0.06f) * _flexion;
                _anim.bodyRotation = Quaternion.AngleAxis(17f * _flexion, transform.right) * _anim.bodyRotation;
            }

            // Le regard suit la balle ; sur l'écran de sélection, il va vers la caméra.
            if (_balle == null)
            {
                PhysiqueBalle balle = FindObjectOfType<PhysiqueBalle>();
                if (balle != null) _balle = balle.transform;
            }
            Vector3 regard = presentation || _balle == null ? new Vector3(0f, 1.4f, -4.5f) : _balle.position;
            bool sansRegard = (_retour > 0f || EnPause) && !presentation;
            _anim.SetLookAtWeight(sansRegard ? 0f : 0.75f, 0.15f, 0.85f, 0f, 0.6f);
            _anim.SetLookAtPosition(regard);
        }

        private void Pied(AvatarIKGoal pied, float leve, float ecart, float poids)
        {
            Vector3 position = _anim.GetIKPosition(pied) + transform.right * ecart * poids;
            Quaternion rotation = _anim.GetIKRotation(pied);
            _anim.SetIKPositionWeight(pied, poids);
            _anim.SetIKRotationWeight(pied, poids);
            _anim.SetIKPosition(pied, position + Vector3.up * leve);
            _anim.SetIKRotation(pied, rotation);
        }
    }

    /// <summary>
    /// Copie modifiable des maillages animés d'un personnage, pour retoucher
    /// sa silhouette (pieds rentrés dans des baskets, jambes de pantalon
    /// affinées en jambes nues, accessoire retiré). Les sommets se lisent et
    /// s'écrivent en coordonnées du monde, dans la pose de repos du modèle
    /// qui vient d'être créé (avant toute animation).
    /// </summary>
    public class RetoucheMaillage
    {
        public readonly SkinnedMeshRenderer[] rendus;
        public readonly Mesh[] copies;
        public readonly Vector3[][] sommets;
        private readonly BoneWeight[][] _poids;
        private readonly Matrix4x4[][] _versMonde, _versMaillage;
        private bool _modifie;

        public RetoucheMaillage(GameObject corps)
        {
            rendus = corps.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            int n = rendus.Length;
            copies = new Mesh[n];
            sommets = new Vector3[n][];
            _poids = new BoneWeight[n][];
            _versMonde = new Matrix4x4[n][];
            _versMaillage = new Matrix4x4[n][];
            for (int r = 0; r < n; r++)
            {
                Mesh m = rendus[r].sharedMesh;
                if (m == null || !m.isReadable) continue;
                BoneWeight[] poids = m.boneWeights;
                Vector3[] s = m.vertices;
                if (poids.Length != s.Length) continue;
                Transform[] os = rendus[r].bones;
                Matrix4x4[] liaisons = m.bindposes;
                _versMonde[r] = new Matrix4x4[os.Length];
                _versMaillage[r] = new Matrix4x4[os.Length];
                for (int b = 0; b < os.Length && b < liaisons.Length; b++)
                {
                    Matrix4x4 M = os[b] != null ? os[b].localToWorldMatrix * liaisons[b]
                                                : rendus[r].transform.localToWorldMatrix;
                    _versMonde[r][b] = M;
                    _versMaillage[r][b] = M.inverse;
                }
                copies[r] = Object.Instantiate(m);
                copies[r].name = m.name + "_retouche";
                sommets[r] = s;
                _poids[r] = poids;
            }
        }

        /// <summary>Nombre de sommets du rendu r (0 s'il n'est pas modifiable).</summary>
        public int Nombre(int r) { return sommets[r] != null ? sommets[r].Length : 0; }

        private int Os(int r, int v)
        {
            int b = _poids[r][v].boneIndex0;
            return b >= 0 && b < _versMonde[r].Length ? b : 0;
        }

        public Vector3 Monde(int r, int v)
        {
            return _versMonde[r][Os(r, v)].MultiplyPoint3x4(sommets[r][v]);
        }

        public void Placer(int r, int v, Vector3 monde)
        {
            sommets[r][v] = _versMaillage[r][Os(r, v)].MultiplyPoint3x4(monde);
            _modifie = true;
        }

        /// <summary>
        /// Pour chaque os du rendu r : vrai s'il est l'os donné ou l'un de ses
        /// descendants (et pas un descendant de l'os exclu).
        /// </summary>
        public bool[] OsSous(int r, Transform racine, Transform exclu = null)
        {
            Transform[] os = rendus[r].bones;
            bool[] res = new bool[os.Length];
            for (int b = 0; b < os.Length; b++)
            {
                res[b] = os[b] != null && racine != null && os[b].IsChildOf(racine) &&
                         (exclu == null || !os[b].IsChildOf(exclu));
            }
            return res;
        }

        /// <summary>Vrai si le sommet est porté surtout (≥ 50 %) par un os marqué.</summary>
        public bool PortePar(int r, int v, bool[] marque)
        {
            BoneWeight p = _poids[r][v];
            return p.weight0 >= 0.5f && p.boneIndex0 >= 0 && p.boneIndex0 < marque.Length && marque[p.boneIndex0];
        }

        /// <summary>
        /// Installe les copies retouchées sur les rendus (ou les libère si rien
        /// n'a changé). Les copies installées sont ajoutées à la liste, pour
        /// être détruites quand le personnage est reconstruit.
        /// </summary>
        public void Terminer(System.Collections.Generic.List<Mesh> installees)
        {
            for (int r = 0; r < rendus.Length; r++)
            {
                if (copies[r] == null) continue;
                if (!_modifie) { Object.Destroy(copies[r]); continue; }
                copies[r].vertices = sommets[r];
                copies[r].RecalculateBounds();
                rendus[r].sharedMesh = copies[r];
                installees.Add(copies[r]);
            }
        }
    }
}
