using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PingPongIA
{
    /// <summary>
    /// L'interface pendant le match : tableau de score, annonces, mesures
    /// de performance (images par seconde, mémoire vive, temps de décision
    /// des IA), statistiques du match, pause et écran de fin. Elle gère
    /// aussi les raccourcis clavier.
    /// </summary>
    public class InterfaceJeu : MonoBehaviour
    {
        public GestionnaireMatch match;
        public PhysiqueBalle balle;
        public ControleurIA iaGauche, iaDroite;
        public ControleurJoueur joueurGauche, joueurDroite;
        public Raquette raquetteGauche, raquetteDroite;
        public EffetsSecondaires effets;
        public ConstructeurScene decor;
        public GameObject[] obstacles;
        public Personnage[] personnages = new Personnage[2];
        public AnnonceurVocal annonceur;
        public EffetsShow show;
        /// <summary>Quitter le jeu à la fin du match (option -quitter).</summary>
        public bool quitterALaFin;

        private Canvas _canvas;
        private Text _scoreG, _scoreD, _nomG, _nomD, _sousG, _sousD, _manche, _manches;
        private Image _serviceG, _serviceD, _barreG, _barreD;
        private Text _annonce, _sousAnnonce, _eclair, _echange, _etatBas, _mesures, _stats, _consigne;
        private GameObject _panneauMesures, _panneauStats, _panneauFin, _panneauPause;
        private Text _finTitre, _finDetail;

        private int _dernierG = -1, _dernierD = -1;
        private float _elanG, _elanD, _chronoAnnonce, _dureeAnnonce, _chronoEclair;
        private float _fps = 60f, _chronoMesures, _chronoObjets, _ramPic;
        private int _objets;
        private bool _panneaux = true;
        private bool _pause;
        private bool _enJeu;
        /// <summary>Vrai quand les joueurs ont changé de côté un nombre impair de fois (réglages inversés).</summary>
        private bool _cotesInverses;
        /// <summary>Vrai pendant un vrai match (faux pendant la démonstration du menu).</summary>
        public bool EnJeu { get { return _enJeu; } }
        private string _fichierRapport = "";
        private readonly StringBuilder _sb = new StringBuilder(512);

        // ------------------------------------------------------------------
        // Construction
        // ------------------------------------------------------------------

        public void Construire()
        {
            _canvas = OutilsUI.CreerCanvas("CanvasJeu", transform, 10);
            Transform racine = _canvas.transform;
            Vector2 haut = new Vector2(0.5f, 1f);
            Vector2 centre = new Vector2(0.5f, 0.5f);

            // --- Tableau de score -------------------------------------------
            Image tableau = OutilsUI.CreerPanneau("Score", racine, OutilsUI.FOND);
            OutilsUI.Placer(tableau, haut, new Vector2(0f, -22f), new Vector2(940f, 120f));
            Transform t = tableau.transform;

            _barreG = OutilsUI.CreerPanneau("BarreG", t, ConstructeurScene.COULEUR_GAUCHE);
            OutilsUI.Placer(_barreG, new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(8f, 84f));
            _barreD = OutilsUI.CreerPanneau("BarreD", t, ConstructeurScene.COULEUR_DROITE);
            OutilsUI.Placer(_barreD, new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(8f, 84f));

            _nomG = OutilsUI.CreerTexte("NomG", t, "", 30, OutilsUI.TEXTE, TextAnchor.MiddleLeft);
            OutilsUI.Placer(_nomG, new Vector2(0f, 0.5f), new Vector2(40f, 14f), new Vector2(230f, 40f));
            _sousG = OutilsUI.CreerTexte("SousG", t, "", 17, OutilsUI.TEXTE_DISCRET, TextAnchor.MiddleLeft);
            OutilsUI.Placer(_sousG, new Vector2(0f, 0.5f), new Vector2(40f, -20f), new Vector2(230f, 26f));

            _nomD = OutilsUI.CreerTexte("NomD", t, "", 30, OutilsUI.TEXTE, TextAnchor.MiddleRight);
            OutilsUI.Placer(_nomD, new Vector2(1f, 0.5f), new Vector2(-40f, 14f), new Vector2(230f, 40f));
            _sousD = OutilsUI.CreerTexte("SousD", t, "", 17, OutilsUI.TEXTE_DISCRET, TextAnchor.MiddleRight);
            OutilsUI.Placer(_sousD, new Vector2(1f, 0.5f), new Vector2(-40f, -20f), new Vector2(230f, 26f));

            _scoreG = OutilsUI.CreerTexte("ScoreG", t, "0", 78, ConstructeurScene.COULEUR_GAUCHE);
            OutilsUI.Placer(_scoreG, centre, new Vector2(-105f, 0f), new Vector2(130f, 100f));
            _scoreD = OutilsUI.CreerTexte("ScoreD", t, "0", 78, ConstructeurScene.COULEUR_DROITE);
            OutilsUI.Placer(_scoreD, centre, new Vector2(105f, 0f), new Vector2(130f, 100f));

            _manche = OutilsUI.CreerTexte("Manche", t, "MANCHE 1", 15, OutilsUI.TEXTE_DISCRET);
            OutilsUI.Placer(_manche, centre, new Vector2(0f, 36f), new Vector2(160f, 22f));
            _manches = OutilsUI.CreerTexte("Manches", t, "0 - 0", 26, OutilsUI.TEXTE);
            OutilsUI.Placer(_manches, centre, new Vector2(0f, 2f), new Vector2(120f, 36f));
            Text libelle = OutilsUI.CreerTexte("Libelle", t, "manches", 14, OutilsUI.TEXTE_DISCRET);
            OutilsUI.Placer(libelle, centre, new Vector2(0f, -30f), new Vector2(120f, 20f));

            _serviceG = OutilsUI.CreerDisque("ServiceG", t, OutilsUI.ACCENT);
            OutilsUI.Placer(_serviceG, centre, new Vector2(-190f, 0f), new Vector2(18f, 18f));
            _serviceD = OutilsUI.CreerDisque("ServiceD", t, OutilsUI.ACCENT);
            OutilsUI.Placer(_serviceD, centre, new Vector2(190f, 0f), new Vector2(18f, 18f));

            // --- Annonces ------------------------------------------------------
            _annonce = OutilsUI.CreerTexte("Annonce", racine, "", 84, OutilsUI.TEXTE);
            OutilsUI.Placer(_annonce, new Vector2(0.5f, 0.66f), new Vector2(0f, 0f), new Vector2(1500f, 110f));
            OutilsUI.Ombrer(_annonce);
            _sousAnnonce = OutilsUI.CreerTexte("SousAnnonce", racine, "", 32, OutilsUI.TEXTE);
            OutilsUI.Placer(_sousAnnonce, new Vector2(0.5f, 0.66f), new Vector2(0f, -78f), new Vector2(1200f, 44f));
            OutilsUI.Ombrer(_sousAnnonce);
            _eclair = OutilsUI.CreerTexte("Eclair", racine, "", 60, OutilsUI.ACCENT);
            _eclair.fontStyle = FontStyle.Italic;
            OutilsUI.Placer(_eclair, new Vector2(0.5f, 0.80f), new Vector2(0f, 0f), new Vector2(900f, 80f));
            OutilsUI.Ombrer(_eclair);

            // Consigne au joueur (« Espace pour servir »).
            _consigne = OutilsUI.CreerTexte("Consigne", racine, "", 34, OutilsUI.ACCENT);
            OutilsUI.Placer(_consigne, new Vector2(0.5f, 0.24f), new Vector2(0f, 0f), new Vector2(1300f, 50f));
            OutilsUI.Ombrer(_consigne);

            // --- Bas de l'écran ---------------------------------------------------
            Image bandeau = OutilsUI.CreerPanneau("Echange", racine, OutilsUI.FOND);
            OutilsUI.Placer(bandeau, new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(470f, 52f));
            _echange = OutilsUI.CreerTexte("Texte", bandeau.transform, "", 22, OutilsUI.TEXTE);
            OutilsUI.Etendre(_echange);

            Text aide = OutilsUI.CreerTexte("Aide", racine,
                "F1 mode   C caméra   T vitesse   O obstacles   Tab mesures   Échap ou Start : pause",
                17, OutilsUI.TEXTE_DISCRET);
            OutilsUI.Placer(aide, new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(1500f, 28f));
            OutilsUI.Ombrer(aide);

            _etatBas = OutilsUI.CreerTexte("Etat", racine, "", 18, OutilsUI.TEXTE, TextAnchor.MiddleRight);
            OutilsUI.Placer(_etatBas, new Vector2(1f, 0f), new Vector2(-28f, 66f), new Vector2(520f, 28f));
            OutilsUI.Ombrer(_etatBas);

            // --- Mesures (à droite) et statistiques (à gauche) ---------------------
            Image mesures = OutilsUI.CreerPanneau("Mesures", racine, OutilsUI.FOND);
            OutilsUI.Placer(mesures, new Vector2(1f, 1f), new Vector2(-22f, -22f), new Vector2(400f, 372f));
            _panneauMesures = mesures.gameObject;
            _mesures = OutilsUI.CreerTexte("Texte", mesures.transform, "", 16, OutilsUI.TEXTE, TextAnchor.UpperLeft);
            _mesures.lineSpacing = 1.12f;
            OutilsUI.Etendre(_mesures, 20f);

            Image stats = OutilsUI.CreerPanneau("Stats", racine, OutilsUI.FOND);
            OutilsUI.Placer(stats, new Vector2(0f, 1f), new Vector2(22f, -22f), new Vector2(400f, 250f));
            _panneauStats = stats.gameObject;
            _stats = OutilsUI.CreerTexte("Texte", stats.transform, "", 16, OutilsUI.TEXTE, TextAnchor.UpperLeft);
            _stats.lineSpacing = 1.12f;
            OutilsUI.Etendre(_stats, 22f);

            ConstruireFin(racine);
            ConstruirePause(racine);
        }

        private GameObject Voile(string nom, Transform racine, Vector2 taille, out Transform contenu)
        {
            Image voile = OutilsUI.CreerPanneau(nom, racine, new Color(0f, 0f, 0f, 0.55f), false);
            voile.raycastTarget = true;
            OutilsUI.Etendre(voile);
            Image cadre = OutilsUI.CreerPanneau("Cadre", voile.transform, new Color(0.04f, 0.05f, 0.10f, 0.96f));
            OutilsUI.Placer(cadre, new Vector2(0.5f, 0.5f), Vector2.zero, taille);
            contenu = cadre.transform;
            voile.gameObject.SetActive(false);
            return voile.gameObject;
        }

        private void ConstruireFin(Transform racine)
        {
            Transform c;
            _panneauFin = Voile("Fin", racine, new Vector2(820f, 520f), out c);
            Vector2 haut = new Vector2(0.5f, 1f);

            Text titre = OutilsUI.CreerTexte("Titre", c, "VICTOIRE", 26, OutilsUI.TEXTE_DISCRET);
            OutilsUI.Placer(titre, haut, new Vector2(0f, -40f), new Vector2(700f, 36f));
            _finTitre = OutilsUI.CreerTexte("Vainqueur", c, "", 76, OutilsUI.TEXTE);
            OutilsUI.Placer(_finTitre, haut, new Vector2(0f, -84f), new Vector2(760f, 100f));
            _finDetail = OutilsUI.CreerTexte("Detail", c, "", 21, OutilsUI.TEXTE);
            _finDetail.lineSpacing = 1.15f;
            OutilsUI.Placer(_finDetail, haut, new Vector2(0f, -200f), new Vector2(720f, 170f));

            Button rejouer = OutilsUI.CreerBouton("Rejouer", c, "REJOUER  (R)", 26, OutilsUI.ACCENT,
                                                  new Color(0.08f, 0.06f, 0.02f), Rejouer);
            OutilsUI.Placer(rejouer, new Vector2(0.5f, 0f), new Vector2(1f, 0f), new Vector2(-12f, 40f), new Vector2(330f, 70f));
            OutilsUI.ParDefaut(rejouer, 1.5f);
            Button menu = OutilsUI.CreerBouton("Menu", c, "MENU  (M)", 26, new Color(0.2f, 0.23f, 0.33f),
                                               OutilsUI.TEXTE, RetourMenu);
            OutilsUI.Placer(menu, new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(12f, 40f), new Vector2(330f, 70f));
        }

        private void ConstruirePause(Transform racine)
        {
            Transform c;
            _panneauPause = Voile("Pause", racine, new Vector2(520f, 440f), out c);
            Vector2 haut = new Vector2(0.5f, 1f);

            Text titre = OutilsUI.CreerTexte("Titre", c, "PAUSE", 54, OutilsUI.TEXTE);
            OutilsUI.Placer(titre, haut, new Vector2(0f, -36f), new Vector2(460f, 70f));

            Button reprendre = OutilsUI.CreerBouton("Reprendre", c, "REPRENDRE", 26, OutilsUI.ACCENT,
                                                    new Color(0.08f, 0.06f, 0.02f), () => Pause(false));
            OutilsUI.Placer(reprendre, haut, new Vector2(0f, -140f), new Vector2(400f, 70f));
            OutilsUI.ParDefaut(reprendre, 0.15f);
            Button menu = OutilsUI.CreerBouton("Menu", c, "MENU", 26, new Color(0.2f, 0.23f, 0.33f),
                                               OutilsUI.TEXTE, RetourMenu);
            OutilsUI.Placer(menu, haut, new Vector2(0f, -230f), new Vector2(400f, 70f));
            Button quitter = OutilsUI.CreerBouton("Quitter", c, "QUITTER", 26, new Color(0.2f, 0.23f, 0.33f),
                                                  OutilsUI.TEXTE, Application.Quit);
            OutilsUI.Placer(quitter, haut, new Vector2(0f, -320f), new Vector2(400f, 70f));
        }

        public void Brancher()
        {
            match.SurPoint += (gagnant, raison) =>
            {
                Color c = gagnant == 0 ? ConstructeurScene.COULEUR_GAUCHE : ConstructeurScene.COULEUR_DROITE;
                Annoncer(raison, "Point pour " + match.Nom(gagnant), c, 1.5f);
                if (personnages[gagnant] != null) personnages[gagnant].Reagir(true);
                if (personnages[1 - gagnant] != null) personnages[1 - gagnant].Reagir(false);
            };
            match.SurAnnonce += (message) => Annoncer(message, "", OutilsUI.TEXTE, 2.4f);

            // Changement de côté : les joueurs marchent jusqu'à l'autre bout de la
            // table ; une fois arrivés, tout ce qui dépend du côté est échangé.
            match.SurChangementDeCote += (apresPause) =>
            {
                for (int i = 0; i < personnages.Length; i++)
                {
                    if (personnages[i] != null) personnages[i].ChangerDeCote(apresPause);
                }
            };
            match.JoueursEnPlace = () =>
            {
                for (int i = 0; i < personnages.Length; i++)
                {
                    if (personnages[i] != null && personnages[i].ChangementEnCours) return false;
                }
                return true;
            };
            match.SurEchangeCotes += ChangerDeCotes;
            match.SurFinPartie += FinDePartie;
            if (effets != null) effets.SurSmash += (cote) => { _eclair.text = "SMASH !"; _chronoEclair = 0.9f; };
        }

        // ------------------------------------------------------------------
        // Modes de jeu
        // ------------------------------------------------------------------

        /// <summary>Affiche ou masque toute l'interface de match.</summary>
        public void Afficher(bool visible)
        {
            if (_canvas != null) _canvas.enabled = visible;
        }

        /// <summary>
        /// Applique les personnages et les couleurs choisis : joueurs,
        /// raquettes, tableau de score. (Les néons de l'arène suivent seuls.)
        /// </summary>
        public void AppliquerApparence()
        {
            for (int cote = 0; cote < 2; cote++)
            {
                Color c = ReglagesPartie.Couleur(cote);
                if (personnages[cote] != null) personnages[cote].Appliquer(ReglagesPartie.Profil(cote), c);
                Raquette r = cote == 0 ? raquetteGauche : raquetteDroite;
                if (r != null) r.Colorer(c);
            }
            if (_barreG == null) return;
            _barreG.color = ReglagesPartie.Couleur(0);
            _barreD.color = ReglagesPartie.Couleur(1);
            Color sg = Color.Lerp(ReglagesPartie.Couleur(0), Color.white, 0.15f);
            Color sd = Color.Lerp(ReglagesPartie.Couleur(1), Color.white, 0.15f);
            sg.a = 1f; sd.a = 1f;
            _scoreG.color = sg;
            _scoreD.color = sd;
        }

        /// <summary>
        /// Le « show » d'un personnage qu'on vient de choisir : il danse sous
        /// son projecteur, la caméra s'approche, ses supporters se lèvent.
        /// </summary>
        /// <summary>Essai (-essaishow) : rejoue le show du joueur de gauche pendant le match.</summary>
        public static bool essaiShow;
        private void EssaiShow() { Spectacle(0); }

        public void Spectacle(int cote)
        {
            if (personnages[cote] != null)
            {
                personnages[cote].Spectacle(3.6f);
                if (show != null)
                {
                    int perso = cote == 0 ? ReglagesPartie.personnageGauche : ReglagesPartie.personnageDroite;
                    show.Lancer(perso, personnages[cote].transform.position, ReglagesPartie.Couleur(cote), false);
                }
            }
            if (decor == null) return;
            decor.Flash(0.25f);
            if (decor.Foule != null) decor.Foule.Exciter(cote, 1.3f);
            if (decor.CameraJeu != null) decor.CameraJeu.Focaliser(cote, 3.2f);
        }

        /// <summary>Écran de sélection : le jeu s'arrête, les deux joueurs posent face à la caméra.</summary>
        public void Presenter(bool actif)
        {
            for (int cote = 0; cote < 2; cote++)
            {
                if (personnages[cote] != null) personnages[cote].presentation = actif;
            }
            if (decor != null && decor.CameraJeu != null) decor.CameraJeu.presentation = actif;
            if (actif)
            {
                match.partieCommencee = false;
                match.Reinitialiser();
            }
            else if (!_enJeu)
            {
                // Sans IA, personne ne joue en fond d'écran : la table attend les joueurs.
                match.partieCommencee = ConfigJeu.AVEC_IA;
            }
        }

        /// <summary>Pendant le menu : les deux IA jouent en fond d'écran.</summary>
        public void LancerDemonstration()
        {
            _enJeu = false;
            match.changementsDeCote = false;
            Afficher(false);
            Piloter(0, false, ControleurJoueur.Commandes.Solo);
            Piloter(1, false, ControleurJoueur.Commandes.Solo);
            match.scoreCible = 11;
            match.manchesPourGagner = 99;
            match.partieCommencee = ConfigJeu.AVEC_IA;
            if (decor != null && decor.CameraJeu != null) decor.CameraJeu.modeMenu = true;
            AudioListener.volume = 0.25f;
            ActiverObstacles(false);
        }

        /// <summary>Lance le match avec les réglages choisis sur la page d'accueil.</summary>
        public void Demarrer()
        {
            RetablirCotes();
            _enJeu = true;
            if (essaiShow) InvokeRepeating("EssaiShow", 1.5f, 6f);
            match.changementsDeCote = true;
            Presenter(false);
            AppliquerApparence();
            Afficher(true);
            if (iaGauche != null) iaGauche.ReinitialiserMesures();
            if (iaDroite != null) iaDroite.ReinitialiserMesures();
            AppliquerMode();

            match.scoreCible = ReglagesPartie.pointsParManche;
            match.manchesPourGagner = ReglagesPartie.manchesGagnantes;
            match.Reinitialiser();
            match.partieCommencee = true;

            if (decor != null && decor.CameraJeu != null)
            {
                decor.CameraJeu.modeMenu = false;
                decor.CameraJeu.coteJoueur = ReglagesPartie.humainDroite && !ReglagesPartie.humainGauche ? 1 : 0;
                if (ReglagesPartie.camera >= 0)
                    decor.CameraJeu.vue = (ControleurCamera.Vue)ReglagesPartie.camera;
                else
                    decor.CameraJeu.vue = ReglagesPartie.mode == ConfigJeu.ModeJeu.IaContreJoueur
                        ? ControleurCamera.Vue.Joueur
                        : ControleurCamera.Vue.Diffusion;
            }
            AudioListener.volume = 1f;
            ActiverObstacles(ReglagesPartie.obstacles);
            _panneauFin.SetActive(false);
            Pause(false);
            _panneaux = ReglagesPartie.mesures;
            _panneauMesures.SetActive(_panneaux);
            _panneauStats.SetActive(_panneaux);
            _dernierG = _dernierD = -1;
            Annoncer(ReglagesPartie.NomMode(ReglagesPartie.mode), "Premier à " + match.scoreCible + " points",
                     OutilsUI.TEXTE, 1.6f);
            // Le premier serveur est tiré au sort par l'arbitre (match.Reinitialiser) :
            // le speaker annonce celui qui sert vraiment, pas toujours celui de gauche.
            int persoServeur = match.serveur == 0 ? ReglagesPartie.personnageGauche : ReglagesPartie.personnageDroite;
            Debug.Log("ANNONCE_SERVICE serveur=" + match.serveur + " personnage=" + Personnages.Liste[persoServeur].nom);
            if (annonceur != null) annonceur.Debut(persoServeur);
        }

        /// <summary>Échange les réglages des deux côtés (qui joue, quel personnage, quelle couleur, quelle IA).</summary>
        private void EchangerReglages()
        {
            bool h = ReglagesPartie.humainGauche;
            ReglagesPartie.humainGauche = ReglagesPartie.humainDroite; ReglagesPartie.humainDroite = h;
            int ia = ReglagesPartie.iaGauche;
            ReglagesPartie.iaGauche = ReglagesPartie.iaDroite; ReglagesPartie.iaDroite = ia;
            int p = ReglagesPartie.personnageGauche;
            ReglagesPartie.personnageGauche = ReglagesPartie.personnageDroite; ReglagesPartie.personnageDroite = p;
            int c = ReglagesPartie.couleurGauche;
            ReglagesPartie.couleurGauche = ReglagesPartie.couleurDroite; ReglagesPartie.couleurDroite = c;
            _cotesInverses = !_cotesInverses;
        }

        /// <summary>Remet les réglages dans l'ordre choisi sur la page d'accueil.</summary>
        public void RetablirCotes()
        {
            if (_cotesInverses) EchangerReglages();
        }

        /// <summary>
        /// Les joueurs sont arrivés de l'autre côté de la table (l'arbitre a
        /// déjà échangé scores et service). Chacun garde son personnage, sa
        /// couleur, son IA (avec ce qu'elle a appris) ou ses touches.
        /// </summary>
        private void ChangerDeCotes()
        {
            ControleurJoueur.Commandes cg = joueurGauche.commandes, cd = joueurDroite.commandes;
            EchangerReglages();
            ControleurIA.Echanger(iaGauche, iaDroite);
            Piloter(0, ReglagesPartie.humainGauche, cd);
            Piloter(1, ReglagesPartie.humainDroite, cg);
            RafraichirNoms();
            AppliquerApparence();
            if (decor != null && decor.CameraJeu != null)
                decor.CameraJeu.coteJoueur = ReglagesPartie.humainDroite && !ReglagesPartie.humainGauche ? 1 : 0;
            _dernierG = _dernierD = -1;
        }

        private void Piloter(int cote, bool humain, ControleurJoueur.Commandes commandes)
        {
            ControleurIA ia = cote == 0 ? iaGauche : iaDroite;
            ControleurJoueur joueur = cote == 0 ? joueurGauche : joueurDroite;
            Raquette raquette = cote == 0 ? raquetteGauche : raquetteDroite;

            humain = humain || !ConfigJeu.AVEC_IA;
            if (!humain) ia.Profil = ReglagesPartie.IA(cote);
            ia.enabled = !humain;
            joueur.commandes = commandes;
            joueur.enabled = humain;
            if (humain) raquette.Pilote = joueur; else raquette.Pilote = ia;
        }

        /// <summary>Donne chaque raquette à une IA ou à un joueur, selon le mode.</summary>
        public void AppliquerMode()
        {
            bool humainG = ReglagesPartie.humainGauche;
            bool humainD = ReglagesPartie.humainDroite;

            Piloter(0, humainG, humainD ? ControleurJoueur.Commandes.Gauche : ControleurJoueur.Commandes.Solo);
            Piloter(1, humainD, humainG ? ControleurJoueur.Commandes.Droite : ControleurJoueur.Commandes.Solo);
            RafraichirNoms();
        }

        private void RafraichirNoms()
        {
            bool humainG = ReglagesPartie.humainGauche;
            bool humainD = ReglagesPartie.humainDroite;

            match.noms[0] = ReglagesPartie.Profil(0).nom.ToUpper();
            match.noms[1] = ReglagesPartie.Profil(1).nom.ToUpper();
            _nomG.text = match.noms[0];
            _nomD.text = match.noms[1];
            _sousG.text = humainG ? TexteCommandes(joueurGauche.commandes) : "IA " + iaGauche.NomStrategie;
            _sousD.text = humainD ? TexteCommandes(joueurDroite.commandes) : "IA " + iaDroite.NomStrategie;
        }

        private static string TexteCommandes(ControleurJoueur.Commandes c)
        {
            return c == ControleurJoueur.Commandes.Gauche ? "Joueur · ZQSD, Espace"
                 : c == ControleurJoueur.Commandes.Droite ? "Joueur · flèches, Entrée"
                 : "Joueur · clavier ou manette";
        }

        private void ActiverObstacles(bool actifs)
        {
            if (obstacles == null) return;
            for (int i = 0; i < obstacles.Length; i++)
            {
                if (obstacles[i] != null) obstacles[i].SetActive(actifs);
            }
        }

        // ------------------------------------------------------------------
        // Raccourcis et actions
        // ------------------------------------------------------------------

        private void Pause(bool active)
        {
            _pause = active;
            _panneauPause.SetActive(active);
            Time.timeScale = active ? 0f : ReglagesPartie.vitesseJeu;
        }

        private void Rejouer()
        {
            CancelInvoke("MontrerFin");
            Demarrer();
        }

        private void RetourMenu()
        {
            RetablirCotes();
            Time.timeScale = 1f;
            ReglagesPartie.vitesseJeu = 1f;
            ReglagesPartie.demarrageDirect = false;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private void LireClavier()
        {
            bool fini = match.etat == EtatMatch.FinDePartie;

            if (Entrees.Pause() && !fini) Pause(!_pause);
            if (Input.GetKeyDown(KeyCode.M) && (fini || _pause)) { RetourMenu(); return; }
            if (Input.GetKeyDown(KeyCode.R) && fini) { Rejouer(); return; }
            if (fini) return;
            if (_pause) return;

            if (Input.GetKeyDown(KeyCode.Tab))
            {
                _panneaux = !_panneaux;
                _panneauMesures.SetActive(_panneaux);
                _panneauStats.SetActive(_panneaux);
            }
            if (Input.GetKeyDown(KeyCode.C) && decor != null && decor.CameraJeu != null)
            {
                decor.CameraJeu.VueSuivante();
            }
            if (Input.GetKeyDown(KeyCode.T))
            {
                float v = ReglagesPartie.vitesseJeu;
                ReglagesPartie.vitesseJeu = v < 1.5f ? 2f : (v < 3f ? 4f : 1f);
            }
            if (Input.GetKeyDown(KeyCode.O))
            {
                ReglagesPartie.obstacles = !ReglagesPartie.obstacles;
                ActiverObstacles(ReglagesPartie.obstacles);
                Annoncer(ReglagesPartie.obstacles ? "Obstacles" : "Sans obstacle", "", ConstructeurScene.COULEUR_ACCENT, 1.2f);
            }
            if (Input.GetKeyDown(KeyCode.F1) && ConfigJeu.AVEC_IA)
            {
                ReglagesPartie.mode = (ConfigJeu.ModeJeu)(((int)ReglagesPartie.mode + 1) % 3);
                Demarrer();
            }
        }

        public void Annoncer(string message, string sous, Color couleur, float duree)
        {
            _annonce.text = message;
            _annonce.color = couleur;
            _sousAnnonce.text = sous;
            _dureeAnnonce = duree;
            _chronoAnnonce = duree;
        }

        // ------------------------------------------------------------------
        // Mise à jour
        // ------------------------------------------------------------------

        private void Update()
        {
            if (match == null || _canvas == null) return;

            float dt = Time.unscaledDeltaTime;
            _fps = Mathf.Lerp(_fps, 1f / Mathf.Max(dt, 0.0001f), 0.05f);
            AjusterFluidite(dt);

            if (!_enJeu) return;
            LireClavier();

            // Score : le chiffre « rebondit » quand il change.
            if (match.pointsGauche != _dernierG)
            {
                if (_dernierG >= 0 && match.pointsGauche > _dernierG) _elanG = 1f;
                _dernierG = match.pointsGauche;
                _scoreG.text = _dernierG.ToString();
            }
            if (match.pointsDroite != _dernierD)
            {
                if (_dernierD >= 0 && match.pointsDroite > _dernierD) _elanD = 1f;
                _dernierD = match.pointsDroite;
                _scoreD.text = _dernierD.ToString();
            }
            _elanG = Mathf.MoveTowards(_elanG, 0f, dt * 2.5f);
            _elanD = Mathf.MoveTowards(_elanD, 0f, dt * 2.5f);
            _scoreG.transform.localScale = Vector3.one * (1f + 0.45f * _elanG * _elanG);
            _scoreD.transform.localScale = Vector3.one * (1f + 0.45f * _elanD * _elanD);

            _manche.text = "MANCHE " + match.numeroManche;
            _manches.text = match.manchesGauche + " - " + match.manchesDroite;
            bool service = match.etat != EtatMatch.FinDePartie;
            _serviceG.enabled = service && match.serveur == 0;
            _serviceD.enabled = service && match.serveur == 1;

            // Annonce : elle grossit en apparaissant, puis s'efface.
            if (_chronoAnnonce > 0f)
            {
                _chronoAnnonce -= dt;
                float ecoule = _dureeAnnonce - _chronoAnnonce;
                float alpha = Mathf.Clamp01(_chronoAnnonce / 0.35f);
                float echelle = 1f + 0.5f * Mathf.Exp(-ecoule * 9f);
                _annonce.transform.localScale = Vector3.one * echelle;
                RegleAlpha(_annonce, alpha);
                RegleAlpha(_sousAnnonce, alpha);
            }
            else
            {
                RegleAlpha(_annonce, 0f);
                RegleAlpha(_sousAnnonce, 0f);
            }

            if (_chronoEclair > 0f)
            {
                _chronoEclair -= dt;
                RegleAlpha(_eclair, Mathf.Clamp01(_chronoEclair / 0.4f));
                _eclair.transform.localScale = Vector3.one * (1f + 0.6f * Mathf.Clamp01(_chronoEclair - 0.6f) * 3f);
            }
            else
            {
                RegleAlpha(_eclair, 0f);
            }

            // Le serveur est un joueur : on lui rappelle que c'est à lui de lancer la balle.
            if (match.AttendLeJoueur && !_pause)
            {
                ControleurJoueur j = match.serveur == 0 ? joueurGauche : joueurDroite;
                _consigne.text = match.Nom(match.serveur) + " : " + Entrees.TexteFrappe(j.Profil) +
                                 " (ou bouton A) pour servir";
                RegleAlpha(_consigne, 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 5f));
            }
            else
            {
                RegleAlpha(_consigne, 0f);
            }

            float kmh = balle != null ? balle.NormeVitesse * 3.6f : 0f;
            _echange.text = "ÉCHANGE  <color=#FFC740>" + match.echanges + "</color>      BALLE  <color=#FFC740>" +
                            kmh.ToString("F0") + "</color> km/h";

            string vue = decor != null && decor.CameraJeu != null ? ControleurCamera.NomVue(decor.CameraJeu.vue) : "";
            _etatBas.text = ReglagesPartie.NomMode(ReglagesPartie.mode) + "   ·   " + vue + "   ·   vitesse x" +
                            ReglagesPartie.vitesseJeu.ToString("F0");

            _chronoMesures -= dt;
            if (_chronoMesures <= 0f && _panneaux)
            {
                _chronoMesures = 0.25f;
                EcrireMesures();
                EcrireStats();
            }
        }

        // Les premières secondes (chargement, compilation des shaders) sont
        // toujours saccadées : on ne juge la fluidité qu'après.
        private float _chronoFluidite = 5f;
        private int _alertes, _bonnes;
        private float _blocageRemontee;   // après une baisse, on attend avant de remonter (pas de va-et-vient)

        /// <summary>
        /// Garde le jeu fluide : pour intercepter la balle, il faut la voir
        /// avancer sans à-coups, donc tenir 60 images par seconde. Si
        /// l'affichage reste sous 56 images/s, on allège d'abord
        /// l'anticrénelage, puis la résolution 3D (jamais sous 75 %). Quand
        /// ça redevient fluide pendant longtemps, on remonte la résolution.
        /// </summary>
        private void AjusterFluidite(float dt)
        {
            _chronoFluidite -= dt;
            _blocageRemontee -= dt;
            if (_chronoFluidite > 0f) return;
            _chronoFluidite = 1f;
            var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline
                      as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            if (urp == null) return;

            // Deux mesures lentes d'affilée avant d'agir : un à-coup isolé ne compte pas.
            if (_fps < 56f) { _alertes++; _bonnes = 0; }
            else { _alertes = 0; if (_fps > 59f) _bonnes++; }

            if (_alertes >= 2)
            {
                _alertes = 0;
                _blocageRemontee = 20f;
                if (urp.msaaSampleCount > 1) urp.msaaSampleCount = 1;
                else if (urp.renderScale > 0.76f) urp.renderScale = Mathf.Max(0.75f, urp.renderScale - 0.1f);
            }
            else if (_bonnes >= 5 && _blocageRemontee <= 0f && urp.renderScale < 0.99f)
            {
                _bonnes = 0;
                urp.renderScale = Mathf.Min(1f, urp.renderScale + 0.05f);
            }
        }

        private static void RegleAlpha(Graphic g, float alpha)
        {
            Color c = g.color;
            c.a = alpha;
            g.color = c;
        }

        private void EcrireMesures()
        {
            _chronoObjets -= 0.25f;
            if (_chronoObjets <= 0f)
            {
                _chronoObjets = 2f;
                _objets = FindObjectsOfType<Transform>().Length;
            }

            MesurerProcesseur();
            float ram = MemoireProcessus();
            if (ram > _ramPic) _ramPic = ram;

            _sb.Length = 0;
            _sb.Append("<color=#FFC740>MESURES</color>\n");
            _sb.Append("Images par seconde : ").Append(_fps.ToString("F0")).Append('\n');
            _sb.Append("Processeur : ").Append(_cpu.ToString("F0")).Append(" % d'un cœur (")
               .Append(SystemInfo.processorCount).Append(" cœurs)\n");
            _sb.Append("Mémoire vive : ").Append(ram.ToString("F0")).Append(" Mo\n");
            _sb.Append("Pic de mémoire vive : ").Append(_ramPic.ToString("F0")).Append(" Mo\n");
            _sb.Append("dont allouée par Unity : ").Append(MemoireUnity().ToString("F0")).Append(" Mo\n");
            _sb.Append("Objets dans la scène : ").Append(_objets).Append("\n\n");
            EcrireIA(iaGauche, ReglagesPartie.CouleurHtml(0), match.Nom(0));
            _sb.Append('\n');
            EcrireIA(iaDroite, ReglagesPartie.CouleurHtml(1), match.Nom(1));
            _mesures.text = _sb.ToString();
        }

        private void EcrireIA(ControleurIA ia, string couleur, string titre)
        {
            _sb.Append("<color=").Append(couleur).Append('>').Append(titre).Append("</color>");
            if (ia == null || !ia.enabled)
            {
                _sb.Append(" : joueur\n\n\n\n");
                return;
            }
            JoueurIA j = ia.Joueur;
            ProfilIA p = ia.ProfilActif;
            _sb.Append(" : IA ").Append(ia.NomStrategie).Append('\n');
            _sb.Append("Décision : ").Append(ia.TempsDecisionMoyen.ToString("F3")).Append(" ms en moyenne · max ")
               .Append(ia.TempsDecisionMax.ToString("F2")).Append(" ms\n");
            _sb.Append("Réaction : ").Append((p.reaction * 1000f + ia.TempsDecisionMoyen).ToString("F1"))
               .Append(" ms · cerveau ").Append((j != null ? j.TailleKo : 0f).ToString("F0")).Append(" Ko\n");
            _sb.Append("Expérience : ").Append(j != null ? j.Experience : "").Append('\n');
        }

        private void EcrireStats()
        {
            float moyenne = match.pointsJoues > 0 ? (float)match.echangesCumules / match.pointsJoues : 0f;
            _sb.Length = 0;
            _sb.Append("<color=#FFC740>STATISTIQUES DU MATCH</color>\n");
            _sb.Append("<color=").Append(ReglagesPartie.CouleurHtml(0)).Append('>').Append(match.Nom(0)).Append("</color>\n");
            _sb.Append("Coups gagnants : ").Append(match.coupsGagnants[0]).Append("   ·   Fautes : ")
               .Append(match.fautes[0]).Append('\n');
            _sb.Append("<color=").Append(ReglagesPartie.CouleurHtml(1)).Append('>').Append(match.Nom(1)).Append("</color>\n");
            _sb.Append("Coups gagnants : ").Append(match.coupsGagnants[1]).Append("   ·   Fautes : ")
               .Append(match.fautes[1]).Append("\n\n");
            _sb.Append("Échange moyen : ").Append(moyenne.ToString("F1")).Append(" frappes\n");
            _sb.Append("Échange le plus long : ").Append(match.echangeLePlusLong).Append(" frappes");
            _stats.text = _sb.ToString();
        }

        // ------------------------------------------------------------------
        // Fin de partie et rapport
        // ------------------------------------------------------------------

        private void FinDePartie(int vainqueur)
        {
            if (!_enJeu) return;
            _chronoAnnonce = 0f;   // le panneau de fin remplace l'annonce
            EcrireRapport(vainqueur);

            _finTitre.text = match.Nom(vainqueur);
            _finTitre.color = vainqueur == 0 ? ConstructeurScene.COULEUR_GAUCHE : ConstructeurScene.COULEUR_DROITE;

            float moyenne = match.pointsJoues > 0 ? (float)match.echangesCumules / match.pointsJoues : 0f;
            _sb.Length = 0;
            _sb.Append("Manches : ").Append(string.Join("   ", match.scoresManches.ToArray())).Append('\n');
            _sb.Append(match.Nom(0)).Append(" : ").Append(match.coupsGagnants[0]).Append(" coups gagnants, ")
               .Append(match.fautes[0]).Append(" fautes\n");
            _sb.Append(match.Nom(1)).Append(" : ").Append(match.coupsGagnants[1]).Append(" coups gagnants, ")
               .Append(match.fautes[1]).Append(" fautes\n");
            _sb.Append("Échange moyen : ").Append(moyenne.ToString("F1")).Append(" frappes\n");
            if (_fichierRapport.Length > 0)
            {
                _sb.Append("<size=15><color=#9EADCC>Résultat ajouté à ").Append(_fichierRapport).Append("</color></size>");
            }
            _finDetail.text = _sb.ToString();

            // Le vainqueur fait son grand show ; le tableau des résultats attend qu'on l'ait vu.
            if (personnages[vainqueur] != null)
            {
                personnages[vainqueur].Spectacle(7f);
                if (show != null)
                {
                    int perso = vainqueur == 0 ? ReglagesPartie.personnageGauche : ReglagesPartie.personnageDroite;
                    show.Lancer(perso, personnages[vainqueur].transform.position, ReglagesPartie.Couleur(vainqueur), true);
                }
            }
            if (decor != null && decor.CameraJeu != null) decor.CameraJeu.Celebrer(vainqueur, 4.2f);
            Invoke("MontrerFin", quitterALaFin ? 0.1f : 4.5f);

            if (quitterALaFin) Invoke("Quitter", 2f);
        }

        private void MontrerFin()
        {
            if (match.etat == EtatMatch.FinDePartie) _panneauFin.SetActive(true);
        }

        private void Quitter()
        {
            Application.Quit();
        }

        /// <summary>Ajoute le résultat du match à un fichier CSV (pour comparer les IA).</summary>
        private void EcrireRapport(int vainqueur)
        {
            try
            {
                string chemin = Path.Combine(Application.persistentDataPath, "matchs.csv");
                bool nouveau = !File.Exists(chemin);
                CultureInfo c = CultureInfo.InvariantCulture;
                using (StreamWriter f = new StreamWriter(chemin, true, Encoding.UTF8))
                {
                    if (nouveau)
                    {
                        f.WriteLine("date;mode;gauche;droite;vainqueur;manches;points_joues;" +
                                    "gagnants_gauche;fautes_gauche;gagnants_droite;fautes_droite;" +
                                    "echange_moyen;echange_max;decision_ms_gauche;decision_max_gauche;" +
                                    "decision_ms_droite;decision_max_droite;ram_pic_mo;images_par_seconde;obstacles;processeur_pct");
                    }
                    float moyenne = match.pointsJoues > 0 ? (float)match.echangesCumules / match.pointsJoues : 0f;
                    f.WriteLine(string.Join(";", new[]
                    {
                        System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                        ReglagesPartie.NomMode(ReglagesPartie.mode),
                        match.Nom(0) + " (" + ReglagesPartie.Pilote(0) + ")",
                        match.Nom(1) + " (" + ReglagesPartie.Pilote(1) + ")",
                        match.Nom(vainqueur) + " (" + ReglagesPartie.Pilote(vainqueur) + ")",
                        string.Join(" ", match.scoresManches.ToArray()),
                        match.pointsJoues.ToString(),
                        match.coupsGagnants[0].ToString(), match.fautes[0].ToString(),
                        match.coupsGagnants[1].ToString(), match.fautes[1].ToString(),
                        moyenne.ToString("F2", c), match.echangeLePlusLong.ToString(),
                        iaGauche.TempsDecisionMoyen.ToString("F4", c), iaGauche.TempsDecisionMax.ToString("F3", c),
                        iaDroite.TempsDecisionMoyen.ToString("F4", c), iaDroite.TempsDecisionMax.ToString("F3", c),
                        _ramPic.ToString("F0", c), _fps.ToString("F0", c),
                        ReglagesPartie.obstacles ? "oui" : "non",
                        _cpu.ToString("F0", c)
                    }));
                }
                _fichierRapport = chemin;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Rapport non écrit : " + e.Message);
            }
        }

        // ------------------------------------------------------------------
        // Mesures de mémoire
        // ------------------------------------------------------------------

        private double _cpuAvant = -1.0;
        private float _cpuInstant, _cpu;

        /// <summary>
        /// Part du processeur utilisée par le jeu : temps de calcul consommé
        /// par le processus (tous ses fils) depuis la mesure précédente,
        /// divisé par le temps écoulé. 100 % = un cœur occupé en entier.
        /// </summary>
        private void MesurerProcesseur()
        {
            try
            {
                double cpu = System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime.TotalSeconds;
                float maintenant = Time.realtimeSinceStartup;
                if (_cpuAvant >= 0.0 && maintenant > _cpuInstant + 0.05f)
                {
                    float pct = (float)((cpu - _cpuAvant) / (maintenant - _cpuInstant) * 100.0);
                    _cpu = _cpu <= 0f ? pct : Mathf.Lerp(_cpu, pct, 0.3f);
                }
                _cpuAvant = cpu;
                _cpuInstant = maintenant;
            }
            catch (System.Exception)
            {
                _cpu = 0f;
            }
        }

        /// <summary>Mémoire vive réellement occupée par le processus, en Mo (lue dans /proc).</summary>
        public static float MemoireProcessus()
        {
            try
            {
                foreach (string ligne in File.ReadLines("/proc/self/status"))
                {
                    if (!ligne.StartsWith("VmRSS:")) continue;
                    string[] parts = ligne.Split(new[] { ' ', '\t' }, System.StringSplitOptions.RemoveEmptyEntries);
                    return float.Parse(parts[1], CultureInfo.InvariantCulture) / 1024f;
                }
            }
            catch (System.Exception)
            {
                // Hors Linux, /proc n'existe pas : on se rabat sur la mesure d'Unity.
            }
            return MemoireUnity();
        }

        /// <summary>Mémoire allouée par le moteur Unity, en Mo.</summary>
        public static float MemoireUnity()
        {
            return UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024f * 1024f);
        }
    }
}
