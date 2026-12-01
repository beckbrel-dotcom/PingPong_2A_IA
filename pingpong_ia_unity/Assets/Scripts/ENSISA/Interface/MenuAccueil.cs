using UnityEngine;
using UnityEngine.UI;

namespace PingPongIA
{
    /// <summary>
    /// Le menu du jeu, en quatre écrans :
    ///   - accueil : Match, Démonstration IA, Options, Aide, Quitter ;
    ///   - sélection : pour chaque côté, le personnage, le pilote (joueur ou
    ///     l'IA Libre) et la couleur, puis le format du match ;
    ///   - options : son, vitesse, caméra, mesures, plein écran ;
    ///   - aide : règles, commandes, présentation des IA.
    /// Pendant l'accueil, deux IA jouent en fond d'écran ; sur l'écran de
    /// sélection, les deux joueurs posent face à la caméra.
    /// </summary>
    public class MenuAccueil : MonoBehaviour
    {
        public InterfaceJeu interfaceJeu;
        public ControleurIA iaGauche, iaDroite;

        private struct Format
        {
            public string nom;
            public int points;
            public int manches;
            public Format(string n, int p, int m) { nom = n; points = p; manches = m; }
        }

        private static readonly Format[] Formats =
        {
            new Format("Éclair : 5 points", 5, 1),
            new Format("Court : 11 points", 11, 1),
            new Format("Rapide : 2 manches", 11, 2),
            // Formats de compétition : au meilleur des 5 et des 7 manches.
            new Format("Officiel : 3 manches", 11, 3),
            new Format("Championnat : 4 manches", 11, 4)
        };

        private static readonly string[] Vues = { "Automatique", "Diffusion", "Dynamique", "Joueur", "Dessus" };

        private static readonly Vector2 HG = new Vector2(0f, 1f);
        private static readonly Color FOND_BOUTON = new Color(1f, 1f, 1f, 0.09f);
        private static readonly Color ENCRE = new Color(0.08f, 0.06f, 0.02f);

        private GameObject _accueil, _selection, _options, _aide;
        private Button _dernierBouton;
        private int _indexFormat = 2;

        // Écran de sélection (un jeu d'éléments par côté).
        private readonly Text[] _nom = new Text[2];
        private readonly Text[] _personnage = new Text[2];
        private readonly Text[] _pilote = new Text[2];
        private readonly Text[] _description = new Text[2];
        private readonly RectTransform[][] _pastilles = new RectTransform[2][];
        private Text _format, _obstacles;

        // Écran d'options.
        private Text _son, _vitesse, _camera, _mesures, _pleinEcran, _frappe, _difficulte;

        // ------------------------------------------------------------------
        // Construction
        // ------------------------------------------------------------------

        public void Construire()
        {
            for (int i = 0; i < Formats.Length; i++)
            {
                if (Formats[i].points == ReglagesPartie.pointsParManche &&
                    Formats[i].manches == ReglagesPartie.manchesGagnantes) _indexFormat = i;
            }

            Canvas canvas = OutilsUI.CreerCanvas("CanvasMenu", transform, 100);
            _accueil = ConstruireAccueil(canvas.transform);
            _selection = ConstruireSelection(canvas.transform);
            _options = ConstruireOptions(canvas.transform);
            _aide = ConstruireAide(canvas.transform);

            Rafraichir();
            Montrer(_accueil);
        }

        private static GameObject Ecran(string nom, Transform parent)
        {
            GameObject go = new GameObject(nom, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            OutilsUI.Etendre(go.transform);
            return go;
        }

        private void Montrer(GameObject ecran)
        {
            _accueil.SetActive(ecran == _accueil);
            _selection.SetActive(ecran == _selection);
            _options.SetActive(ecran == _options);
            _aide.SetActive(ecran == _aide);
            if (interfaceJeu != null) interfaceJeu.Presenter(ecran == _selection);
        }

        /// <summary>Une ligne de réglage : libellé, flèche gauche, valeur, flèche droite.</summary>
        private Text Ligne(Transform parent, string libelle, float x, float y, float largeurLibelle,
                           float largeurValeur, UnityEngine.Events.UnityAction moins,
                           UnityEngine.Events.UnityAction plus)
        {
            Text nom = OutilsUI.CreerTexte(libelle, parent, libelle, 17, OutilsUI.TEXTE_DISCRET, TextAnchor.MiddleLeft);
            OutilsUI.Placer(nom, HG, new Vector2(x, y), new Vector2(largeurLibelle, 52f));

            float x1 = x + largeurLibelle;
            Button gauche = OutilsUI.CreerBouton("Moins", parent, "<", 24, FOND_BOUTON, OutilsUI.TEXTE, moins);
            OutilsUI.Placer(gauche, HG, new Vector2(x1, y), new Vector2(48f, 52f));
            Button valeur = OutilsUI.CreerBouton("Valeur", parent, "", 20, FOND_BOUTON, OutilsUI.TEXTE, plus);
            OutilsUI.Placer(valeur, HG, new Vector2(x1 + 54f, y), new Vector2(largeurValeur, 52f));
            Button droite = OutilsUI.CreerBouton("Plus", parent, ">", 24, FOND_BOUTON, OutilsUI.TEXTE, plus);
            OutilsUI.Placer(droite, HG, new Vector2(x1 + 60f + largeurValeur, y), new Vector2(48f, 52f));

            // Au clavier : haut et bas passent d'une ligne à l'autre, gauche et droite changent la valeur.
            OutilsUI.HorsNavigation(gauche);
            OutilsUI.HorsNavigation(droite);
            Navigation navigation = valeur.navigation;
            navigation.mode = Navigation.Mode.Vertical;
            valeur.navigation = navigation;
            ReglageClavier reglage = valeur.gameObject.AddComponent<ReglageClavier>();
            reglage.moins = moins;
            reglage.plus = plus;

            return valeur.GetComponentInChildren<Text>();
        }

        // --- Accueil ----------------------------------------------------------

        private GameObject ConstruireAccueil(Transform racine)
        {
            GameObject ecran = Ecran("Accueil", racine);

            Image volet = OutilsUI.CreerPanneau("Volet", ecran.transform, new Color(0.02f, 0.03f, 0.07f, 0.88f), false);
            RectTransform rv = volet.rectTransform;
            rv.anchorMin = new Vector2(0f, 0f);
            rv.anchorMax = new Vector2(0f, 1f);
            rv.pivot = new Vector2(0f, 0.5f);
            rv.anchoredPosition = Vector2.zero;
            rv.sizeDelta = new Vector2(720f, 0f);
            Transform v = volet.transform;

            Image trait = OutilsUI.CreerPanneau("Trait", v, OutilsUI.ACCENT, false);
            OutilsUI.Placer(trait, HG, new Vector2(72f, -62f), new Vector2(90f, 6f));
            Text titre = OutilsUI.CreerTexte("Titre", v, ConfigJeu.AVEC_IA ? "PING-PONG <color=#FFC740>IA</color>"
                                                                           : "PING-<color=#FFC740>PONG</color>", 80,
                                             OutilsUI.TEXTE, TextAnchor.MiddleLeft);
            OutilsUI.Placer(titre, HG, new Vector2(68f, -84f), new Vector2(640f, 100f));
            Text sous = OutilsUI.CreerTexte("SousTitre", v, ConfigJeu.AVEC_IA ? "Le tournoi des intelligences artificielles"
                                                                             : "Tennis de table à deux joueurs", 24,
                                            OutilsUI.TEXTE_DISCRET, TextAnchor.MiddleLeft);
            OutilsUI.Placer(sous, HG, new Vector2(72f, -186f), new Vector2(620f, 36f));

            float y = -290f;
            BoutonMenu(v, "MATCH", ref y, true, () => Montrer(_selection));
            if (ConfigJeu.AVEC_IA) BoutonMenu(v, "DÉMONSTRATION IA", ref y, false, Demonstration);
            BoutonMenu(v, "OPTIONS", ref y, false, () => Montrer(_options));
            BoutonMenu(v, "AIDE", ref y, false, () => Montrer(_aide));
            BoutonMenu(v, "QUITTER", ref y, false, Application.Quit);

            Text pied = OutilsUI.CreerTexte("Pied", v,
                "ENSISA 2A   ·   Intelligence artificielle et apprentissage par renforcement", 15,
                OutilsUI.TEXTE_DISCRET, TextAnchor.MiddleLeft);
            OutilsUI.Placer(pied, new Vector2(0f, 0f), new Vector2(72f, 26f), new Vector2(630f, 24f));
            return ecran;
        }

        private void BoutonMenu(Transform parent, string libelle, ref float y, bool principal,
                                UnityEngine.Events.UnityAction action)
        {
            _dernierBouton = null;
            Button b = OutilsUI.CreerBouton(libelle, parent, libelle, principal ? 34 : 26,
                                            principal ? OutilsUI.ACCENT : FOND_BOUTON,
                                            principal ? ENCRE : OutilsUI.TEXTE, action);
            float hauteur = principal ? 92f : 72f;
            OutilsUI.Placer(b, HG, new Vector2(72f, y), new Vector2(576f, hauteur));
            if (principal) OutilsUI.ParDefaut(b);
            _dernierBouton = b;
            y -= hauteur + 16f;
        }

        // --- Sélection des joueurs ---------------------------------------------

        private GameObject ConstruireSelection(Transform racine)
        {
            GameObject ecran = Ecran("Selection", racine);

            Text titre = OutilsUI.CreerTexte("Titre", ecran.transform, "CHOIX DES JOUEURS", 46, OutilsUI.TEXTE);
            OutilsUI.Placer(titre, new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(900f, 60f));
            OutilsUI.Ombrer(titre);

            ConstruireCarte(ecran.transform, 0);
            ConstruireCarte(ecran.transform, 1);

            // Panneau central : format du match et lancement.
            Image centre = OutilsUI.CreerPanneau("Match", ecran.transform, OutilsUI.FOND);
            OutilsUI.Placer(centre, new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(560f, 316f));
            Transform c = centre.transform;
            _format = Ligne(c, "FORMAT", 24f, -22f, 130f, 270f, () => ChangerFormat(-1), () => ChangerFormat(1));
            _obstacles = Ligne(c, "OBSTACLES", 24f, -82f, 130f, 270f, BasculerObstacles, BasculerObstacles);

            Button jouer = OutilsUI.CreerBouton("Jouer", c, "JOUER", 36, OutilsUI.ACCENT, ENCRE, Jouer);
            OutilsUI.ParDefaut(jouer);
            OutilsUI.Placer(jouer, HG, new Vector2(24f, -152f), new Vector2(512f, 84f));
            Button retour = OutilsUI.CreerBouton("Retour", c, "RETOUR", 20, FOND_BOUTON, OutilsUI.TEXTE,
                                                 () => Montrer(_accueil));
            OutilsUI.Placer(retour, HG, new Vector2(24f, -250f), new Vector2(512f, 46f));
            return ecran;
        }

        private void ConstruireCarte(Transform parent, int cote)
        {
            Image carte = OutilsUI.CreerPanneau(cote == 0 ? "CarteGauche" : "CarteDroite", parent, OutilsUI.FOND);
            Vector2 ancre = new Vector2(cote == 0 ? 0f : 1f, 0f);
            OutilsUI.Placer(carte, ancre, new Vector2(cote == 0 ? 36f : -36f, 36f), new Vector2(610f, 400f));
            Transform t = carte.transform;

            Text cotes = OutilsUI.CreerTexte("Cote", t, cote == 0 ? "CÔTÉ GAUCHE" : "CÔTÉ DROIT", 16,
                                             OutilsUI.TEXTE_DISCRET, TextAnchor.MiddleLeft);
            OutilsUI.Placer(cotes, HG, new Vector2(28f, -18f), new Vector2(300f, 24f));
            _nom[cote] = OutilsUI.CreerTexte("Nom", t, "", 46, OutilsUI.TEXTE, TextAnchor.MiddleLeft);
            OutilsUI.Placer(_nom[cote], HG, new Vector2(28f, -42f), new Vector2(554f, 60f));

            int k = cote;
            _personnage[cote] = Ligne(t, "PERSONNAGE", 28f, -116f, 156f, 280f,
                                      () => ChangerPersonnage(k, -1), () => ChangerPersonnage(k, 1));
            _pilote[cote] = Ligne(t, "PILOTE", 28f, -176f, 156f, 280f,
                                  () => ChangerPilote(k, -1), () => ChangerPilote(k, 1));

            Text libelle = OutilsUI.CreerTexte("Couleur", t, "COULEUR", 17, OutilsUI.TEXTE_DISCRET, TextAnchor.MiddleLeft);
            OutilsUI.Placer(libelle, HG, new Vector2(28f, -236f), new Vector2(156f, 52f));

            _pastilles[cote] = new RectTransform[Personnages.Couleurs.Length];
            for (int i = 0; i < Personnages.Couleurs.Length; i++)
            {
                int index = i;
                Image pastille = OutilsUI.CreerDisque("Pastille" + i, t, Color.white);
                pastille.raycastTarget = true;
                Button b = pastille.gameObject.AddComponent<Button>();
                b.targetGraphic = pastille;
                ColorBlock couleurs = b.colors;
                couleurs.normalColor = Personnages.Couleurs[i];
                couleurs.highlightedColor = Color.Lerp(Personnages.Couleurs[i], Color.white, 0.3f);
                couleurs.pressedColor = Personnages.Couleurs[i];
                couleurs.selectedColor = Personnages.Couleurs[i];
                b.colors = couleurs;
                Navigation navigation = b.navigation;
                navigation.mode = Navigation.Mode.Automatic;
                b.navigation = navigation;
                pastille.gameObject.AddComponent<SurbrillanceSelection>();
                b.onClick.AddListener(() => ChoisirCouleur(k, index));

                RectTransform rt = pastille.rectTransform;
                rt.anchorMin = HG;
                rt.anchorMax = HG;
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(206f + i * 49f, -262f);
                rt.sizeDelta = new Vector2(38f, 38f);
                _pastilles[cote][i] = rt;
            }

            _description[cote] = OutilsUI.CreerTexte("Description", t, "", 17, OutilsUI.TEXTE_DISCRET,
                                                     TextAnchor.UpperLeft);
            _description[cote].lineSpacing = 1.1f;
            OutilsUI.Placer(_description[cote], HG, new Vector2(28f, -302f), new Vector2(554f, 88f));
        }

        // --- Options et aide ------------------------------------------------------

        private Transform Fenetre(GameObject ecran, string titre, Vector2 taille)
        {
            Image voile = OutilsUI.CreerPanneau("Voile", ecran.transform, new Color(0f, 0f, 0f, 0.5f), false);
            OutilsUI.Etendre(voile);
            Image cadre = OutilsUI.CreerPanneau("Cadre", ecran.transform, new Color(0.04f, 0.05f, 0.10f, 0.95f));
            OutilsUI.Placer(cadre, new Vector2(0.5f, 0.5f), Vector2.zero, taille);

            Text t = OutilsUI.CreerTexte("Titre", cadre.transform, titre, 44, OutilsUI.TEXTE, TextAnchor.MiddleLeft);
            OutilsUI.Placer(t, HG, new Vector2(48f, -34f), new Vector2(taille.x - 96f, 60f));
            Image trait = OutilsUI.CreerPanneau("Trait", cadre.transform, OutilsUI.ACCENT, false);
            OutilsUI.Placer(trait, HG, new Vector2(50f, -100f), new Vector2(70f, 5f));

            Button retour = OutilsUI.CreerBouton("Retour", cadre.transform, "RETOUR", 22, OutilsUI.ACCENT, ENCRE,
                                                 () => Montrer(_accueil));
            OutilsUI.Placer(retour, new Vector2(1f, 0f), new Vector2(-48f, 40f), new Vector2(260f, 60f));
            OutilsUI.ParDefaut(retour);
            return cadre.transform;
        }

        private GameObject ConstruireOptions(Transform racine)
        {
            GameObject ecran = Ecran("Options", racine);
            Transform c = Fenetre(ecran, "OPTIONS", new Vector2(820f, 736f));

            float y = -136f;
            _difficulte = Ligne(c, "DIFFICULTÉ", 48f, y, 270f, 340f, () => ChangerDifficulte(-1), () => ChangerDifficulte(1)); y -= 66f;
            _son = Ligne(c, "SON", 48f, y, 270f, 340f, BasculerSon, BasculerSon); y -= 66f;
            _vitesse = Ligne(c, "VITESSE DU JEU", 48f, y, 270f, 340f, () => ChangerVitesse(-1), () => ChangerVitesse(1)); y -= 66f;
            _camera = Ligne(c, "CAMÉRA DE DÉPART", 48f, y, 270f, 340f, () => ChangerCamera(-1), () => ChangerCamera(1)); y -= 66f;
            _mesures = Ligne(c, "MESURES À L'ÉCRAN", 48f, y, 270f, 340f, BasculerMesures, BasculerMesures); y -= 66f;
            _pleinEcran = Ligne(c, "PLEIN ÉCRAN", 48f, y, 270f, 340f, BasculerPleinEcran, BasculerPleinEcran); y -= 66f;
            _frappe = Ligne(c, "FRAPPE", 48f, y, 270f, 340f, BasculerFrappe, BasculerFrappe);
            return ecran;
        }

        private GameObject ConstruireAide(Transform racine)
        {
            GameObject ecran = Ecran("Aide", racine);
            Transform c = Fenetre(ecran, "AIDE", new Vector2(1640f, 860f));

            Colonne(c, 48f, "LES RÈGLES",
                "Le service rebondit d'abord dans le camp du serveur, puis dans le camp adverse.\n\n" +
                "Si le service touche le filet et retombe dans le bon camp, il est à rejouer : c'est un « let ».\n\n" +
                "La balle doit rebondir une fois, et une seule, dans votre camp avant d'être frappée. La volée est interdite.\n\n" +
                "Balle dehors, balle dans le filet ou deux rebonds : le point va à l'adversaire.\n\n" +
                "Deux services chacun. Une manche se gagne avec deux points d'écart.");

            Colonne(c, 572f, "LES COMMANDES",
                "<color=#FFC740>Un joueur contre une IA</color>\n" +
                "Flèches ou ZQSD : déplacer la raquette.\nEspace ou Entrée : servir, puis frapper quand la balle arrive.\n" +
                "Maj ou X : smash. La direction tenue oriente le coup.\n\n" +
                "<color=#FFC740>Deux joueurs</color>\n" +
                "À gauche : ZQSD, Espace, Maj gauche.\nÀ droite : flèches, Entrée, Maj droite.\n\n" +
                "<color=#FFC740>Manette</color>\n" +
                "Stick ou croix : se déplacer. A : servir et frapper. B : smash. Start : pause.\n\n" +
                "<color=#FFC740>Menus</color>\n" +
                "Flèches ou stick, Entrée ou A pour valider, Échap ou B pour revenir.\n\n" +
                "<color=#FFC740>Pendant le match</color>\n" +
                "C caméra   ·   T vitesse   ·   O obstacles\nTab mesures   ·   Échap pause");

            if (ConfigJeu.AVEC_IA)
            {
                Colonne(c, 1096f, "LES IA LIBRES",
                    "Deux IA sans modèle : elles ne connaissent ni la physique, ni les règles, ni la table, mais " +
                    "peuvent jouer tous les coups. Elles voient la balle, agissent et apprennent seules de leurs " +
                    "points gagnés et perdus (Q(λ)).\n\n" +
                    "<color=#FFC740>" + ProfilsIA.Profil(ProfilsIA.MEILLEURE).nom + "</color> : la plus performante " +
                    "(compromis victoires et temps de réaction), forte partout.\n" +
                    "<color=#FFC740>Attaquante</color> : forte dans certaines situations, les coups rapides et liftés.\n\n" +
                    "Processeur, mémoire vive, images par seconde et temps de décision s'affichent pendant le match (Tab).");
            }
            else
            {
                Colonne(c, 1096f, "LE MATCH",
                    "Deux joueurs s'affrontent sur le même clavier, ou avec deux manettes.\n\n" +
                    "Choisissez votre personnage et votre couleur, puis le format du match : de 5 points " +
                    "à 4 manches gagnantes.\n\n" +
                    "Les joueurs changent de côté après chaque manche.\n\n" +
                    "Images par seconde, processeur et mémoire vive s'affichent pendant le match (Tab).");
            }
            return ecran;
        }

        private void Colonne(Transform parent, float x, string titre, string contenu)
        {
            Text t = OutilsUI.CreerTexte(titre, parent, titre, 22, OutilsUI.ACCENT, TextAnchor.MiddleLeft);
            OutilsUI.Placer(t, HG, new Vector2(x, -128f), new Vector2(480f, 34f));
            Text texte = OutilsUI.CreerTexte("Texte", parent, contenu, 19, OutilsUI.TEXTE, TextAnchor.UpperLeft);
            texte.lineSpacing = 1.15f;
            OutilsUI.Placer(texte, HG, new Vector2(x, -176f), new Vector2(480f, 560f));
        }

        // ------------------------------------------------------------------
        // Actions
        // ------------------------------------------------------------------

        private void ChangerPersonnage(int cote, int pas)
        {
            int n = Personnages.Liste.Length;
            int autre = cote == 0 ? ReglagesPartie.personnageDroite : ReglagesPartie.personnageGauche;
            int index = cote == 0 ? ReglagesPartie.personnageGauche : ReglagesPartie.personnageDroite;
            do { index = (index + pas + n) % n; } while (index == autre);   // pas deux fois le même joueur
            if (cote == 0) ReglagesPartie.personnageGauche = index; else ReglagesPartie.personnageDroite = index;
            Appliquer();
            if (interfaceJeu != null) interfaceJeu.Spectacle(cote);   // le nouveau venu fait son numéro
        }

        /// <summary>
        /// Le pilote d'un côté : un joueur, ou l'une des IA Libres
        /// (Joueur → chaque IA du jeu → Joueur).
        /// </summary>
        private void ChangerPilote(int cote, int pas)
        {
            if (!ConfigJeu.AVEC_IA) return;
            int[] ias = ProfilsIA.EnJeu;
            int n = ias.Length + 1;                      // 0 = joueur, puis chaque IA du jeu
            int actuel = ReglagesPartie.Humain(cote) ? 0 : System.Array.IndexOf(ias, ReglagesPartie.IA(cote)) + 1;
            int choix = (actuel + pas + n) % n;
            bool humain = choix == 0;
            if (cote == 0) ReglagesPartie.humainGauche = humain; else ReglagesPartie.humainDroite = humain;
            if (!humain)
            {
                if (cote == 0) ReglagesPartie.iaGauche = ias[choix - 1]; else ReglagesPartie.iaDroite = ias[choix - 1];
            }
            Rafraichir();
        }

        private void ChoisirCouleur(int cote, int index)
        {
            int ancienne = cote == 0 ? ReglagesPartie.couleurGauche : ReglagesPartie.couleurDroite;
            int autre = cote == 0 ? ReglagesPartie.couleurDroite : ReglagesPartie.couleurGauche;
            if (index == autre)
            {
                // Les deux côtés échangent leurs couleurs : ils restent distincts.
                if (cote == 0) ReglagesPartie.couleurDroite = ancienne; else ReglagesPartie.couleurGauche = ancienne;
            }
            if (cote == 0) ReglagesPartie.couleurGauche = index; else ReglagesPartie.couleurDroite = index;
            Appliquer();
        }

        private void Appliquer()
        {
            if (interfaceJeu != null) interfaceJeu.AppliquerApparence();
            Rafraichir();
        }

        private void ChangerFormat(int pas)
        {
            _indexFormat = (_indexFormat + pas + Formats.Length) % Formats.Length;
            ReglagesPartie.pointsParManche = Formats[_indexFormat].points;
            ReglagesPartie.manchesGagnantes = Formats[_indexFormat].manches;
            Rafraichir();
        }

        private void BasculerObstacles() { ReglagesPartie.obstacles = !ReglagesPartie.obstacles; Rafraichir(); }
        private void BasculerSon() { ReglagesPartie.son = !ReglagesPartie.son; Rafraichir(); }
        private void ChangerDifficulte(int pas)
        {
            ReglagesPartie.difficulte = (ReglagesPartie.Difficulte)(((int)ReglagesPartie.difficulte + pas + 3) % 3);
            Rafraichir();
        }

        private void BasculerFrappe() { ReglagesPartie.frappeAuto = !ReglagesPartie.frappeAuto; Rafraichir(); }
        private void BasculerMesures() { ReglagesPartie.mesures = !ReglagesPartie.mesures; Rafraichir(); }

        private void BasculerPleinEcran()
        {
            Screen.fullScreen = !Screen.fullScreen;
            _pleinEcran.text = !Screen.fullScreen ? "Oui" : "Non";   // le changement n'est effectif qu'à l'image suivante
        }

        private void ChangerVitesse(int pas)
        {
            float[] vitesses = { 1f, 2f, 4f };
            int i = 0;
            for (int k = 0; k < vitesses.Length; k++)
            {
                if (Mathf.Approximately(vitesses[k], ReglagesPartie.vitesseJeu)) i = k;
            }
            ReglagesPartie.vitesseJeu = vitesses[(i + pas + vitesses.Length) % vitesses.Length];
            Rafraichir();
        }

        private void ChangerCamera(int pas)
        {
            ReglagesPartie.camera = (ReglagesPartie.camera + 1 + pas + Vues.Length) % Vues.Length - 1;
            Rafraichir();
        }

        private string Decrire(int cote)
        {
            if (!ReglagesPartie.Humain(cote))
            {
                string d = ProfilsIA.Profil(ReglagesPartie.IA(cote)).description;
                if (ReglagesPartie.IA(cote) == ProfilsIA.MEILLEURE) d = "<color=#FFC740>La plus performante.</color> " + d;
                return d;
            }
            if (!ReglagesPartie.Humain(1 - cote))
            {
                return "Flèches ou ZQSD (ou stick de la manette) pour déplacer la raquette. Espace (bouton A) pour servir " +
                       "et frapper, Maj (bouton B) pour smasher.";
            }
            return cote == 0 ? "ZQSD pour se déplacer, Espace pour servir et frapper, Maj gauche pour smasher. Manette 1."
                             : "Flèches pour se déplacer, Entrée pour servir et frapper, Maj droite pour smasher. Manette 2.";
        }

        private void Rafraichir()
        {
            for (int cote = 0; cote < 2; cote++)
            {
                Color couleur = Color.Lerp(ReglagesPartie.Couleur(cote), Color.white, 0.15f);
                couleur.a = 1f;
                _nom[cote].text = ReglagesPartie.Profil(cote).nom.ToUpper() +
                    "   <size=22><color=#FFC740>" + ReglagesPartie.Profil(cote).titre + "</color></size>";
                _nom[cote].color = couleur;
                _personnage[cote].text = ReglagesPartie.Profil(cote).nom;
                _pilote[cote].text = ReglagesPartie.Pilote(cote);
                _description[cote].text = Decrire(cote);

                int choisie = cote == 0 ? ReglagesPartie.couleurGauche : ReglagesPartie.couleurDroite;
                for (int i = 0; i < _pastilles[cote].Length; i++)
                {
                    _pastilles[cote][i].localScale = Vector3.one * (i == choisie ? 1.35f : 0.85f);
                }
            }

            _format.text = Formats[_indexFormat].nom;
            _obstacles.text = ReglagesPartie.obstacles ? "Oui" : "Non";
            _son.text = ReglagesPartie.son ? "Oui" : "Non";
            _vitesse.text = "x" + ReglagesPartie.vitesseJeu.ToString("F0");
            _camera.text = Vues[ReglagesPartie.camera + 1];
            _mesures.text = ReglagesPartie.mesures ? "Oui" : "Non";
            _pleinEcran.text = Screen.fullScreen ? "Oui" : "Non";
            _frappe.text = ReglagesPartie.frappeAuto ? "Automatique" : "À la touche";
            _difficulte.text = ReglagesPartie.NomsDifficulte[(int)ReglagesPartie.difficulte];
        }

        private void Update()
        {
            // Tout le menu se pilote au clavier et à la manette : flèches ou stick
            // pour passer d'un bouton à l'autre, Entrée ou A pour valider (voir
            // GardeSelection), Échap ou B pour revenir en arrière.
            if (!_accueil.activeSelf && Entrees.Retour()) Montrer(_accueil);
        }

        private void Demonstration()
        {
            ReglagesPartie.humainGauche = false;
            ReglagesPartie.humainDroite = false;
            Jouer();
        }

        private void Jouer()
        {
            if (interfaceJeu != null) interfaceJeu.Demarrer();
            Destroy(gameObject);
        }
    }
}
