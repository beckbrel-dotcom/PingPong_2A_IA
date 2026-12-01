using UnityEngine;

namespace PingPongIA
{
    /// <summary>
    /// Point d'entrée du jeu : il crée le décor, la balle, les raquettes,
    /// les IA, l'arbitre, les effets et l'interface, puis les relie.
    /// La scène Unity ne contient que cet objet.
    ///
    /// Options de la ligne de commande (pour les démonstrations et les
    /// séries de matchs automatiques) :
    ///   -auto            saute la page d'accueil
    ///   -mode 0|1|2      IA contre IA, joueur contre IA, joueur contre joueur
    ///   -cerveauneuf     l'IA Libre part de zéro (rien appris)
    ///   -entrainer N     entraîne l'IA Libre sur N points, sans image, puis quitte
    ///                    (-sortie fichier, -courbe fichier.csv, -continuer fichier)
    ///   -points N        points par manche        -manches N   manches gagnantes
    ///   -vitesse X       vitesse du temps         -obstacles   active les obstacles
    ///   -quitter         ferme le jeu à la fin du match
    /// </summary>
    public class AssembleurJeu : MonoBehaviour
    {
        private static bool _argumentsLus;
        private bool _quitterALaFin;

        private void Start()
        {
            Construire();
        }

        private void LireArguments()
        {
            string[] a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length; i++)
            {
                string suivant = i + 1 < a.Length ? a[i + 1] : "";
                int n;
                float f;
                switch (a[i])
                {
                    case "-quitter": _quitterALaFin = true; break;
                    case "-sansgenerique": ReglagesPartie.generique = false; break;
                    case "-essaifrappe": ControleurJoueur.essaiPlacement = true; break;
                    case "-essaihumain": ControleurJoueur.essaiHumain = true; break;
                    case "-essaishow": InterfaceJeu.essaiShow = true; break;
                }
                if (_argumentsLus) continue;
                switch (a[i])
                {
                    case "-auto": ReglagesPartie.demarrageDirect = true; break;
                    case "-obstacles": ReglagesPartie.obstacles = true; break;
                    case "-sansaide": ReglagesPartie.aideJoueur = false; break;
                    case "-vue":
                        if (int.TryParse(suivant, out n)) ReglagesPartie.camera = Mathf.Clamp(n, -1, 3);
                        break;
                    case "-difficulte":
                        if (int.TryParse(suivant, out n)) ReglagesPartie.difficulte = (ReglagesPartie.Difficulte)Mathf.Clamp(n, 0, 2);
                        break;
                    case "-mode":
                        if (int.TryParse(suivant, out n)) ReglagesPartie.mode = (ConfigJeu.ModeJeu)Mathf.Clamp(n, 0, 2);
                        break;
                    case "-cerveauneuf": CerveauIA.neuf = true; break;
                    case "-entrainer":
                        if (int.TryParse(suivant, out n)) EntrainementIA.points = Mathf.Max(0, n);
                        break;
                    case "-sortie": EntrainementIA.sortie = suivant; break;
                    case "-courbe": EntrainementIA.courbe = suivant; break;
                    case "-continuer": EntrainementIA.depart = suivant; break;
                    case "-adversaires": EntrainementIA.adversaires = suivant.Split(','); break;
                    case "-etapes":
                        if (int.TryParse(suivant, out n)) EntrainementIA.etapes = Mathf.Max(0, n);
                        break;
                    case "-epsilonmin":
                        if (float.TryParse(suivant, System.Globalization.NumberStyles.Float,
                                           System.Globalization.CultureInfo.InvariantCulture, out f))
                            CerveauIA.EPSILON_MIN = Mathf.Clamp01(f);
                        break;
                    case "-alphamin":
                        if (float.TryParse(suivant, System.Globalization.NumberStyles.Float,
                                           System.Globalization.CultureInfo.InvariantCulture, out f))
                            CerveauIA.ALPHA_MIN = Mathf.Clamp01(f);
                        break;
                    case "-profil":
                        if (ProfilsIA.Index(suivant) >= 0) EntrainementIA.profil = ProfilsIA.Index(suivant);
                        break;
                    case "-bonus":
                        // -bonus x : bonus d'attaque du profil entraîné (pour régler la spécialisation).
                        if (float.TryParse(suivant, System.Globalization.NumberStyles.Float,
                                           System.Globalization.CultureInfo.InvariantCulture, out f))
                            ProfilsIA.Profil(EntrainementIA.profil).bonusAttaque = Mathf.Max(0f, f);
                        break;
                    case "-tournoi":
                        if (int.TryParse(suivant, out n)) EntrainementIA.tournoi = Mathf.Max(0, n);
                        break;
                    case "-cerveaux": CerveauIA.dossier = suivant; break;
                    case "-ia":
                        // -ia G,D : IA de gauche et de droite (polyvalente, attaquante, prudente, reactive).
                        string[] noms = suivant.Split(',');
                        if (noms.Length == 2)
                        {
                            if (ProfilsIA.Index(noms[0]) >= 0) ReglagesPartie.iaGauche = ProfilsIA.Index(noms[0]);
                            if (ProfilsIA.Index(noms[1]) >= 0) ReglagesPartie.iaDroite = ProfilsIA.Index(noms[1]);
                        }
                        break;
                    case "-grosplan":
                        if (int.TryParse(suivant, out n)) ControleurCamera.grosPlan = Mathf.Clamp(n, 0, 3);
                        break;
                    case "-personnages":
                        // -personnages G,D : index des personnages de gauche et de droite.
                        string[] ids = suivant.Split(',');
                        if (ids.Length == 2 && int.TryParse(ids[0], out n))
                        {
                            ReglagesPartie.personnageGauche = Mathf.Clamp(n, 0, Personnages.Liste.Length - 1);
                            if (int.TryParse(ids[1], out n))
                                ReglagesPartie.personnageDroite = Mathf.Clamp(n, 0, Personnages.Liste.Length - 1);
                        }
                        break;
                    case "-points":
                        if (int.TryParse(suivant, out n)) ReglagesPartie.pointsParManche = Mathf.Max(1, n);
                        break;
                    case "-manches":
                        if (int.TryParse(suivant, out n)) ReglagesPartie.manchesGagnantes = Mathf.Max(1, n);
                        break;
                    case "-vitesse":
                        if (float.TryParse(suivant, System.Globalization.NumberStyles.Float,
                                           System.Globalization.CultureInfo.InvariantCulture, out f))
                            ReglagesPartie.vitesseJeu = Mathf.Clamp(f, 0.25f, 8f);
                        break;
                }
            }
            _argumentsLus = true;
        }

        public void Construire()
        {
            LireArguments();
            if (EntrainementIA.points > 0)
            {
                // Mode entraînement : l'IA Libre joue contre elle-même, sans image, puis le jeu se ferme.
                EntrainementIA.Lancer();
                Application.Quit();
                return;
            }
            if (EntrainementIA.tournoi > 0)
            {
                // Tournoi entre les IA Libres, sans image, puis le jeu se ferme.
                EntrainementIA.Tournoi();
                Application.Quit();
                return;
            }
            Time.fixedDeltaTime = SimulateurBalle.DT;
            Time.timeScale = ReglagesPartie.vitesseJeu;
            QualitySettings.vSyncCount = 1;

            // Réglages de rendu : la salle est petite, inutile de calculer des ombres au loin.
            // On repart toujours en pleine qualité : pleine résolution et anticrénelage
            // MSAA x4 (avant : MSAA désactivé, d'où des bords en escalier, et une
            // résolution réduite qui restait coincée d'une partie à l'autre).
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline
                      as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            if (urp != null)
            {
                urp.shadowDistance = 14f;
                urp.shadowCascadeCount = 1;
                // MSAA x2 : bords lisses, mais assez léger pour tenir 60 images/s
                // sur une carte graphique intégrée (x4 faisait tomber sous 50).
                urp.msaaSampleCount = 2;
                urp.renderScale = 1f;
            }

            // --- Décor --------------------------------------------------------
            GameObject goDecor = new GameObject("Decor");
            ConstructeurScene decor = goDecor.AddComponent<ConstructeurScene>();
            decor.Construire();

            // --- Balle ----------------------------------------------------------
            GameObject goBalle = new GameObject("Balle");
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(sphere.GetComponent<Collider>());
            sphere.transform.SetParent(goBalle.transform, false);
            sphere.transform.localScale = Vector3.one * 0.05f;
            sphere.GetComponent<MeshRenderer>().sharedMaterial =
                FabriqueMateriau.CreerLueur(new Color(1f, 0.93f, 0.72f), 1.7f);
            PhysiqueBalle balle = goBalle.AddComponent<PhysiqueBalle>();

            // --- Raquettes -------------------------------------------------------
            Raquette gauche = CreerRaquette("RaquetteGauche", 0, ConstructeurScene.COULEUR_GAUCHE);
            Raquette droite = CreerRaquette("RaquetteDroite", 1, ConstructeurScene.COULEUR_DROITE);

            // --- Joueurs : un personnage derrière chaque raquette -------------------
            Personnage persoGauche = CreerPersonnage(gauche);
            Personnage persoDroite = CreerPersonnage(droite);

            // --- Arbitre -----------------------------------------------------------
            GameObject goMatch = new GameObject("Arbitre");
            GestionnaireMatch match = goMatch.AddComponent<GestionnaireMatch>();
            match.balle = balle;
            match.raquetteGauche = gauche;
            match.raquetteDroite = droite;
            balle.arbitre = match;
            balle.raquettes = new[] { gauche, droite };
            match.Brancher();

            // --- Pilotes : une IA et un joueur possibles de chaque côté -------------
            ControleurIA iaGauche = CreerIA(gauche, droite, balle, match);
            ControleurIA iaDroite = CreerIA(droite, gauche, balle, match);
            ControleurJoueur joueurGauche = CreerJoueur(gauche, balle, match);
            ControleurJoueur joueurDroite = CreerJoueur(droite, balle, match);

            // --- Obstacles ----------------------------------------------------------
            GameObject[] obstacles = new GameObject[2];
            for (int i = 0; i < 2; i++)
            {
                GameObject go = new GameObject("Obstacle" + i);
                ObstacleFlottant o = go.AddComponent<ObstacleFlottant>();
                o.centre = new Vector3(0f, ConfigJeu.HAUTEUR_TABLE + 0.42f, i == 0 ? -0.38f : 0.38f);
                o.phase = i * 0.5f;
                go.transform.position = o.centre;
                balle.obstacles.Add(o);
                obstacles[i] = go;
                go.SetActive(false);
            }

            // --- Effets ---------------------------------------------------------------
            GameObject goEffets = new GameObject("Effets");
            EffetsSecondaires effets = goEffets.AddComponent<EffetsSecondaires>();
            effets.balle = balle;
            effets.match = match;
            effets.decor = decor;
            if (decor.CameraJeu != null) decor.CameraJeu.balle = balle;

            // --- Interface --------------------------------------------------------------
            GameObject goInterface = new GameObject("Interface");
            InterfaceJeu ihm = goInterface.AddComponent<InterfaceJeu>();
            ihm.match = match;
            ihm.balle = balle;
            ihm.iaGauche = iaGauche;
            ihm.iaDroite = iaDroite;
            ihm.joueurGauche = joueurGauche;
            ihm.joueurDroite = joueurDroite;
            ihm.raquetteGauche = gauche;
            ihm.raquetteDroite = droite;
            ihm.effets = effets;
            ihm.decor = decor;
            ihm.obstacles = obstacles;
            ihm.personnages = new[] { persoGauche, persoDroite };
            ihm.quitterALaFin = _quitterALaFin;

            // --- Shows : effets spéciaux du choix du personnage et de la victoire ----
            ihm.show = new GameObject("EffetsShow").AddComponent<EffetsShow>();

            // --- Speaker : il annonce les manches et la victoire --------------------
            AnnonceurVocal annonceur = new GameObject("Annonceur").AddComponent<AnnonceurVocal>();
            ihm.annonceur = annonceur;
            match.SurFinManche += (numero, gagnant, a, b) =>
            {
                if (!ihm.EnJeu) return;
                int perso = gagnant == 0 ? ReglagesPartie.personnageGauche : ReglagesPartie.personnageDroite;
                int mg = gagnant == 0 ? match.manchesGauche : match.manchesDroite;
                int mp = gagnant == 0 ? match.manchesDroite : match.manchesGauche;
                if (mg >= match.manchesPourGagner) annonceur.FinDeMatch(perso, a, b, mg, mp);
                else
                {
                    annonceur.FinDeManche(numero, perso, a, b, mg, mp);
                    // Pause entre deux manches : chacun va s'essuyer à sa chaise.
                    if (persoGauche != null) persoGauche.Pause();
                    if (persoDroite != null) persoDroite.Pause();
                }
            };
            ihm.Construire();
            ihm.Brancher();
            ihm.AppliquerApparence();

            // Fin de chaque point : l'IA en est informée (en match elle n'apprend
            // plus, voir ControleurIA) ; le journal garde une trace.
            match.SurPoint += (gagnant, raison) =>
            {
                // Récompense de l'arbitre aux côtés pilotés par une IA.
                if (iaGauche.enabled) iaGauche.NotifierFinPoint(gagnant == 0);
                if (iaDroite.enabled) iaDroite.NotifierFinPoint(gagnant == 1);
                Debug.Log("POINT gagnant=" + ReglagesPartie.Pilote(gagnant) + " raison=" + raison +
                          " echanges=" + match.echanges + " score=" + match.pointsGauche + "-" + match.pointsDroite);
            };
            match.SurFinPartie += (vainqueur) =>
            {
                Debug.Log("FIN vainqueur=" + ReglagesPartie.Pilote(vainqueur));
                if (ControleurJoueur.essaiHumain) Debug.Log(ControleurJoueur.EssaiBilan());
            };

            // --- Page d'accueil ou démarrage direct ---------------------------------------
            if (ReglagesPartie.demarrageDirect)
            {
                ihm.Demarrer();
            }
            else
            {
                ihm.LancerDemonstration();
                System.Action ouvrirMenu = () =>
                {
                    GameObject goMenu = new GameObject("MenuAccueil");
                    MenuAccueil menu = goMenu.AddComponent<MenuAccueil>();
                    menu.interfaceJeu = ihm;
                    menu.iaGauche = iaGauche;
                    menu.iaDroite = iaDroite;
                    menu.Construire();
                };
                if (ReglagesPartie.generique)
                {
                    // Juste après le logo Unity : le générique du projet, puis le menu.
                    new GameObject("Generique").AddComponent<Generique>().surFin = ouvrirMenu;
                }
                else
                {
                    ouvrirMenu();
                }
            }
        }

        private Raquette CreerRaquette(string nom, int cote, Color couleur)
        {
            GameObject go = new GameObject(nom);
            Raquette r = go.AddComponent<Raquette>();
            r.cote = cote;
            r.ConstruireVisuel(couleur);
            r.Replacer();
            return r;
        }

        private Personnage CreerPersonnage(Raquette raquette)
        {
            GameObject go = new GameObject(raquette.cote == 0 ? "PersonnageGauche" : "PersonnageDroit");
            Personnage p = go.AddComponent<Personnage>();
            p.raquette = raquette;
            return p;
        }

        private ControleurIA CreerIA(Raquette raquette, Raquette adversaire, PhysiqueBalle balle,
                                    GestionnaireMatch match)
        {
            GameObject go = new GameObject(raquette.cote == 0 ? "IA_Gauche" : "IA_Droite");
            ControleurIA ia = go.AddComponent<ControleurIA>();
            ia.raquette = raquette;
            ia.adversaire = adversaire;
            ia.balle = balle;
            ia.arbitre = match;
            ia.Profil = ReglagesPartie.IA(raquette.cote);
            raquette.Pilote = ia;
            return ia;
        }

        private ControleurJoueur CreerJoueur(Raquette raquette, PhysiqueBalle balle, GestionnaireMatch match)
        {
            GameObject go = new GameObject(raquette.cote == 0 ? "Joueur_Gauche" : "Joueur_Droite");
            ControleurJoueur joueur = go.AddComponent<ControleurJoueur>();
            joueur.raquette = raquette;
            joueur.balle = balle;
            joueur.arbitre = match;
            joueur.enabled = false;
            return joueur;
        }
    }
}
