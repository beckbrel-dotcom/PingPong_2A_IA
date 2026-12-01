using UnityEngine;

namespace PingPongIA
{
    /// <summary>
    /// Toutes les constantes du jeu, en mètres et en secondes (unités SI).
    /// Les dimensions de la table, du filet et de la balle sont celles des
    /// règles officielles du tennis de table.
    /// </summary>
    public static class ConfigJeu
    {
        // --- Table (axe X : d'un joueur à l'autre, axe Z : largeur) --------
        public const float LONGUEUR_TABLE = 2.74f;
        public const float LARGEUR_TABLE = 1.525f;
        public const float HAUTEUR_TABLE = 0.76f;
        public const float EPAISSEUR_TABLE = 0.05f;
        public const float HAUTEUR_FILET = 0.1525f;
        public const float DEBORD_FILET = 0.1525f;
        public const float DEMI_LONGUEUR = LONGUEUR_TABLE * 0.5f;
        public const float DEMI_LARGEUR = LARGEUR_TABLE * 0.5f;

        // --- Balle ----------------------------------------------------------
        public const float RAYON_BALLE = 0.02f;
        public const float GRAVITE = -9.81f;
        /// <summary>Frottement de l'air : a = -k |v| v.</summary>
        public const float COEFFICIENT_TRAINEE = 0.04f;
        /// <summary>Force de Magnus : a = k (effet x vitesse).</summary>
        public const float COEFFICIENT_MAGNUS = 0.00055f;
        /// <summary>Perte d'effet par seconde.</summary>
        public const float AMORTISSEMENT_EFFET = 0.55f;
        public const float EFFET_MAX = 600f;
        public const float RESTITUTION_TABLE = 0.86f;
        public const float FROTTEMENT_TABLE = 0.06f;
        /// <summary>Part de l'effet transformée en vitesse au rebond.</summary>
        public const float EFFET_AU_REBOND = 0.0015f;

        // --- Raquettes --------------------------------------------------------
        public const float RAYON_RAQUETTE = 0.085f;
        /// <summary>Distance balle-raquette en dessous de laquelle il y a frappe.</summary>
        public const float PORTEE_RAQUETTE = 0.17f;
        /// <summary>Position de repos : distance au centre de la table.</summary>
        public const float X_RAQUETTE = DEMI_LONGUEUR + 0.20f;
        public const float X_RAQUETTE_MIN = 0.75f;
        public const float X_RAQUETTE_MAX = DEMI_LONGUEUR + 0.75f;
        public const float Z_RAQUETTE_MAX = DEMI_LARGEUR + 0.45f;
        public const float Y_RAQUETTE_MIN = HAUTEUR_TABLE - 0.05f;
        public const float Y_RAQUETTE_MAX = HAUTEUR_TABLE + 0.80f;
        public const float Y_RAQUETTE_REPOS = HAUTEUR_TABLE + 0.18f;
        public const float VITESSE_RAQUETTE_JOUEUR = 3.4f;

        /// <summary>Au-delà de cette vitesse de balle (m/s), la frappe est un smash.</summary>
        public const float VITESSE_SMASH = 11.5f;

        // --- Règles ------------------------------------------------------------
        public const int SCORE_ECART = 2;
        public const float DELAI_SERVICE = 1.3f;
        public const float DELAI_ANNONCE = 1.7f;

        /// <summary>
        /// Vrai : les modes avec IA (IA contre IA, joueur contre IA) sont
        /// proposés. Faux : seul le mode joueur contre joueur existe.
        /// </summary>
        public const bool AVEC_IA = true;

        /// <summary>Tirage gaussien (moyenne 0, écart type 1) : imprécision des gestes.</summary>
        public static float Gauss()
        {
            float u1 = Mathf.Max(Random.value, 1e-6f);
            float u2 = Random.value;
            return Mathf.Sqrt(-2f * Mathf.Log(u1)) * Mathf.Cos(2f * Mathf.PI * u2);
        }

        public enum ModeJeu
        {
            IaContreIa,
            IaContreJoueur,
            JoueurContreJoueur
        }

        /// <summary>-1 pour le joueur de gauche (côté 0), +1 pour celui de droite.</summary>
        public static float Signe(int cote)
        {
            return cote == 0 ? -1f : 1f;
        }

        /// <summary>Côté (0 ou 1) auquel appartient une abscisse.</summary>
        public static int CoteDe(float x)
        {
            return x < 0f ? 0 : 1;
        }
    }

    /// <summary>
    /// Les choix faits sur la page d'accueil. Ils sont statiques : ils
    /// survivent au rechargement de la scène (bouton « Menu »).
    /// </summary>
    public static class ReglagesPartie
    {
        /// <summary>Qui tient chaque raquette : un joueur (vrai) ou une IA (faux).</summary>
        public static bool humainGauche = !ConfigJeu.AVEC_IA;
        public static bool humainDroite = !ConfigJeu.AVEC_IA;

        /// <summary>Quelle IA Libre tient chaque raquette quand ce n'est pas un joueur (index de ProfilsIA).</summary>
        public static int iaGauche = ProfilsIA.MEILLEURE;
        public static int iaDroite = ProfilsIA.Index("attaquante") >= 0 ? ProfilsIA.Index("attaquante") : 0;

        public static int IA(int cote) { return cote == 0 ? iaGauche : iaDroite; }

        /// <summary>Le mode de jeu, déduit de qui tient les raquettes.</summary>
        public static ConfigJeu.ModeJeu mode
        {
            get
            {
                if (humainGauche && humainDroite) return ConfigJeu.ModeJeu.JoueurContreJoueur;
                if (humainGauche || humainDroite) return ConfigJeu.ModeJeu.IaContreJoueur;
                return ConfigJeu.ModeJeu.IaContreIa;
            }
            set
            {
                if (!ConfigJeu.AVEC_IA) value = ConfigJeu.ModeJeu.JoueurContreJoueur;
                humainGauche = value != ConfigJeu.ModeJeu.IaContreIa;
                humainDroite = value == ConfigJeu.ModeJeu.JoueurContreJoueur;
            }
        }

        // --- Apparence : personnage et couleur de chaque côté ----------------
        public static int personnageGauche = 0;
        public static int personnageDroite = 1;
        public static int couleurGauche = 0;
        public static int couleurDroite = 1;

        // --- Options -----------------------------------------------------------
        public static bool mesures = true;
        /// <summary>Faux : le joueur frappe avec sa touche. Vrai : la balle est renvoyée dès qu'elle touche la raquette.</summary>
        public static bool frappeAuto = false;
        public enum Difficulte { Facile, Normal, Difficile }

        /// <summary>
        /// Difficulté pour le joueur humain (menu Options, ou -difficulte 0|1|2) :
        /// À toutes les difficultés, le joueur déplace lui-même sa raquette
        /// (seule la hauteur suit la balle) : le jeu ne joue pas à sa place.
        ///   Facile    : anneau qui montre où aller, grande portée, frappe
        ///               tolérante, coups précis.
        ///   Normal    : anneau, portée et tolérance moyennes, coups imprécis
        ///               si la balle est prise sur le bord de la raquette.
        ///   Difficile : aucune aide.
        /// La difficulté ne change jamais le comportement de l'IA.
        /// </summary>
        public static Difficulte difficulte = Difficulte.Normal;

        public static readonly string[] NomsDifficulte = { "Facile", "Normal", "Difficile" };

        /// <summary>Aide à l'interception (Facile et Normal). -sansaide équivaut à Difficile.</summary>
        public static bool aideJoueur
        {
            get { return difficulte != Difficulte.Difficile; }
            set { if (!value) difficulte = Difficulte.Difficile; else if (difficulte == Difficulte.Difficile) difficulte = Difficulte.Normal; }
        }

        public static bool Facile { get { return difficulte == Difficulte.Facile; } }
        /// <summary>Faux une fois le générique d'ouverture passé.</summary>
        public static bool generique = true;
        /// <summary>Caméra de départ : -1 = automatique, sinon l'une des quatre vues.</summary>
        public static int camera = -1;

        public static bool Humain(int cote) { return !ConfigJeu.AVEC_IA || (cote == 0 ? humainGauche : humainDroite); }
        public static Color Couleur(int cote)
        {
            return Personnages.Couleurs[cote == 0 ? couleurGauche : couleurDroite];
        }
        public static string CouleurHtml(int cote)
        {
            return "#" + ColorUtility.ToHtmlStringRGB(Color.Lerp(Couleur(cote), Color.white, 0.2f));
        }
        public static ProfilPersonnage Profil(int cote)
        {
            return Personnages.Liste[cote == 0 ? personnageGauche : personnageDroite];
        }
        /// <summary>« Joueur » ou « IA Libre », pour l'affichage et les rapports.</summary>
        public static string Pilote(int cote)
        {
            return Humain(cote) ? "Joueur" : "IA " + ProfilsIA.Profil(IA(cote)).nom;
        }
        public static int pointsParManche = 11;
        public static int manchesGagnantes = 2;
        public static bool obstacles = false;
        public static bool son = true;
        /// <summary>Vitesse du temps (1 = normal, 3 = accéléré pour les matchs IA contre IA).</summary>
        public static float vitesseJeu = 1f;
        /// <summary>Vrai si le jeu doit sauter la page d'accueil (option -auto).</summary>
        public static bool demarrageDirect = false;

        public static string NomMode(ConfigJeu.ModeJeu m)
        {
            switch (m)
            {
                case ConfigJeu.ModeJeu.IaContreIa: return "IA contre IA";
                case ConfigJeu.ModeJeu.IaContreJoueur: return "Joueur contre IA";
                default: return "Joueur contre joueur";
            }
        }
    }
}
