using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace PingPongIA
{
    // =====================================================================
    //  IA LIBRE — une IA « sans modèle » (model-free)
    // =====================================================================
    //
    //  Elle ne connaît NI la physique de la balle, NI les règles, NI la table
    //  (ni ses dimensions, ni le filet), et aucun comportement ne lui est dicté.
    //  Elle ne reçoit que :
    //    - ce qu'elle voit : la position et la vitesse de la balle ;
    //    - son propre corps : où se trouve sa raquette ;
    //    - une récompense de l'arbitre à la fin du point : +1 gagné, -1 perdu.
    //  On ne lui dit pas que la balle doit rebondir chez elle avant d'être
    //  frappée, ni à qui c'est le tour, ni où se placer, ni quand un coup est
    //  bon : si elle touche la balle trop tôt (volée) ou la met dehors,
    //  l'arbitre lui retire le point, et elle l'apprend.
    //
    //  Toutes les actions lui sont permises :
    //    1. bouger sa raquette dans toutes les directions, comme avec une
    //       manette (125 mouvements, de l'immobilité à sa vitesse maximale) ;
    //    2. frapper : donner à la balle n'importe quelle vitesse (vers l'avant,
    //       l'arrière, le haut, le bas, les côtés) et n'importe quel effet
    //       (coupé, sans effet, lifté) : 324 coups ;
    //    3. servir : les mêmes 324 coups.
    //  Ce qu'elle voit est découpé sur des grilles régulières (aucun seuil
    //  tiré du jeu). Tout est appris par Q-learning (SARSA pour la Prudente),
    //  d'une décision à la suivante, avec la seule récompense de l'arbitre.
    //
    //  Aucune ligne de l'IA n'appelle le simulateur du jeu, ne lit les
    //  dimensions de la table ou les règles : c'est ce qui en fait une IA « libre ».
    // =====================================================================

    /// <summary>
    /// Une variante de l'IA Libre. Toutes sont « sans modèle » : mêmes
    /// observations, mêmes actions, même récompense de l'arbitre. Elles ne
    /// diffèrent que par leur façon d'apprendre (Q-learning ou SARSA), ce
    /// qu'elles cherchent (bonus d'attaque), leur mémoire et leur temps de
    /// réaction. Le tournoi (EntrainementIA.Tournoi) désigne la plus performante.
    /// </summary>
    public class ProfilIA
    {
        public string id, nom, description, ressource, fichier;
        /// <summary>Vrai : SARSA (on apprend du coup réellement joué ensuite). Faux : Q-learning (du meilleur coup).</summary>
        public bool sarsa;
        /// <summary>Récompense en plus quand un coup rapide ou lifté passe ou gagne le point (spécialisation attaque).</summary>
        public float bonusAttaque;
        /// <summary>Temps entre deux regards sur la balle (s).</summary>
        public float reaction = 0.10f;
        /// <summary>Vrai : proposée dans le jeu. Faux : seulement candidate de l'étude (entraînement et tournoi).</summary>
        public bool enJeu;
        /// <summary>
        /// Entraînement en ligue : IA déjà entraînées (figées) contre lesquelles
        /// elle joue la moitié des points, en plus d'elle-même (ids séparés par
        /// des virgules). Vide : seulement contre elle-même.
        /// </summary>
        public string adversaires = "";
        /// <summary>
        /// Crée un joueur de cette IA. null : l'IA Libre (Q-learning, AgentIA).
        /// Une nouvelle IA met ici sa classe : <c>creer = () => new IAModele()</c>.
        /// </summary>
        public System.Func<JoueurIA> creer;
    }

    public static class ProfilsIA
    {
        public static readonly ProfilIA[] Liste =
        {
            new ProfilIA
            {
                id = "polyvalente", nom = "Polyvalente", ressource = "CerveauIALibre", fichier = "cerveau_ia_libre.txt",
                description = "Q(λ) : elle apprend de chaque point gagné ou perdu en visant le meilleur coup " +
                              "connu. Regard sur la balle toutes les 0,1 s, entraînée contre elle-même."
            },
            new ProfilIA
            {
                id = "attaquante", nom = "Attaquante", ressource = "CerveauIAAttaquante", fichier = "cerveau_ia_attaquante.txt",
                bonusAttaque = 0.6f, enJeu = true,
                description = "Spécialisée dans l'attaque et les effets. Q(λ) avec tous les coups possibles, " +
                              "mais chaque coup rapide ou lifté qui passe lui rapporte plus : elle apprend à attaquer."
            },
            new ProfilIA
            {
                id = "prudente", nom = "Prudente", ressource = "CerveauIAPrudente", fichier = "cerveau_ia_prudente.txt",
                sarsa = true,
                description = "SARSA(λ) : elle apprend de ce qu'elle joue vraiment, essais compris. Elle préfère les " +
                              "coups sûrs qui remettent la balle sur la table."
            },
            new ProfilIA
            {
                id = "reactive", nom = "Réactive", ressource = "CerveauIAReactive", fichier = "cerveau_ia_reactive.txt",
                reaction = 0.05f, enJeu = true, adversaires = "attaquante,prudente,polyvalente,lanceur,lanceur",
                description = "Q(λ). Elle regarde la balle deux fois plus souvent (toutes les " +
                              "0,05 s), et elle s'est entraînée contre elle-même ET contre les autres IA : " +
                              "elle sait renvoyer tous les styles de jeu."
            },
            new ProfilIA
            {
                id = "brute", nom = "Brute", ressource = "CerveauIABrute", fichier = "cerveau_ia_brute.txt",
                reaction = 0.05f, enJeu = true, adversaires = "reactive,attaquante,prudente,polyvalente,lanceur,lanceur",
                creer = () => new IABrute(),
                description = "Q(λ) agressif (0,05 s, ligue). Gros bonus quand elle conclut le point " +
                              "par une frappe puissante/smashée ou un ace au service."
            },
            new ProfilIA
            {
                id = "tempetecalme", nom = "Tempête calme", ressource = "CerveauIATempeteCalme", fichier = "cerveau_ia_tempete_calme.txt",
                reaction = 0.05f, enJeu = true, adversaires = "brute,reactive,attaquante,prudente,polyvalente,lanceur,lanceur",
                creer = () => new IATempeteCalme(),
                description = "Q(λ) (0,05 s, ligue). Capitalise sur les aces au service tout en privilégiant " +
                              "des échanges maîtrisés et propres plutôt que les smashs à risque."
            },

            // ---------------------------------------------------------------
            //  AJOUTER UNE IA : copier IAModele.cs, puis décommenter et adapter
            //  ce bloc (id sans espace ni accent ; ressource = nom du fichier
            //  de mémoire dans Assets/Resources, sans .txt). Voir GUIDE_IA.md.
            // ---------------------------------------------------------------
            // new ProfilIA
            // {
            //     id = "prenom", nom = "Prénom", ressource = "CerveauIAPrenom", fichier = "cerveau_ia_prenom.txt",
            //     reaction = 0.10f, creer = () => new IAPrenom(),
            //     description = "Ce que fait votre IA."
            // },
        };

        /// <summary>
        /// La plus performante d'après le tournoi (ResultatsIA/tournoi_ia.csv) :
        /// c'est l'IA proposée par défaut.
        /// </summary>
        public static int MEILLEURE = 3;

        /// <summary>
        /// Les deux IA du jeu : la plus performante et la spécialisée. Les
        /// autres profils ne servent qu'à l'étude qui a choisi la meilleure.
        /// </summary>
        public static readonly int[] EnJeu = ListerEnJeu();

        private static int[] ListerEnJeu()
        {
            var l = new List<int>();
            for (int i = 0; i < Liste.Length; i++) if (Liste[i].enJeu) l.Add(i);
            return l.ToArray();
        }

        public static ProfilIA Profil(int i) { return Liste[Mathf.Clamp(i, 0, Liste.Length - 1)]; }

        public static int Index(string id)
        {
            for (int i = 0; i < Liste.Length; i++) if (Liste[i].id == id) return i;
            return -1;
        }

        /// <summary>
        /// Crée le joueur de l'IA n° <paramref name="index"/> pour un côté de la
        /// table. L'IA Libre utilise le cerveau donné (ou celui du jeu) ; une
        /// autre IA est créée par son profil et recharge sa mémoire si
        /// <paramref name="charger"/> (fichier du dossier -cerveaux, sinon
        /// Assets/Resources/&lt;ressource&gt;.txt).
        /// </summary>
        public static JoueurIA CreerJoueur(int index, int cote, float plan, float haut,
                                           CerveauIA cerveau = null, bool charger = true)
        {
            ProfilIA p = Profil(index);
            if (p.creer == null)
                return CerveauIA.CreerAgent(cerveau ?? CerveauIA.Pour(index), p, cote, plan, haut);
            JoueurIA j = p.creer();
            j.profil = p;
            j.cote = cote;
            j.plan = plan;
            j.hauteurRepos = haut;
            if (charger)
            {
                string texte = null;
                try
                {
                    if (!string.IsNullOrEmpty(CerveauIA.dossier))
                    {
                        string f = Path.Combine(CerveauIA.dossier, p.ressource + ".txt");
                        if (File.Exists(f)) texte = File.ReadAllText(f);
                    }
                    if (texte == null)
                    {
                        TextAsset livre = Resources.Load<TextAsset>(p.ressource);
                        if (livre != null) texte = livre.text;
                    }
                    if (texte != null) j.Charger(texte);
                }
                catch (System.Exception ex) { Debug.LogWarning("Mémoire de " + p.id + " non relue : " + ex.Message); }
            }
            return j;
        }
    }

    /// <summary>
    /// Le cerveau d'une IA Libre : ce qu'elle a appris (trois tables Q). Il
    /// est partagé par les deux côtés (en IA contre IA, elle apprend en jouant
    /// contre elle-même).
    ///
    /// Rien n'y vient du jeu :
    ///   - ce qu'elle voit est découpé sur des grilles régulières (pas de
    ///     seuil tiré de la table, du filet ou des règles) ;
    ///   - ses actions couvrent tout ce que son corps peut faire : bouger sa
    ///     raquette dans toutes les directions, donner à la balle n'importe
    ///     quelle direction (avant, arrière, haut, bas, côtés) et n'importe
    ///     quel effet (coupé, sans effet, lifté), jusqu'à la vitesse maximale.
    /// </summary>
    public class CerveauIA
    {
        /// <summary>Crée un joueur IA Libre (Q-learning) avec ce cerveau.</summary>
        public static JoueurIA CreerAgent(CerveauIA c, ProfilIA p, int cote, float plan, float haut)
        {
            return new AgentIA(c, p, cote, plan, haut);
        }

        /// <summary>Le cerveau d'un joueur IA Libre, ou null pour une IA ajoutée.</summary>
        public static CerveauIA De(JoueurIA j)
        {
            AgentIA a = j as AgentIA;
            return a != null ? a.cerveau : null;
        }

        // =====================================================================
        //  Perception : des grilles régulières, en mètres et en m/s
        // =====================================================================
        // Pour bouger : où est la balle (grille de 50 cm sur la longueur, de
        // 20 cm en hauteur) et le sens de sa vitesse (vers elle ou non, vers
        // le haut ou non, vers un côté ou l'autre).
        private static readonly float[] GRILLE_LONGUEUR = { -1f, -0.5f, 0f, 0.5f, 1f, 1.5f, 2f };
        private static readonly float[] GRILLE_HAUTEUR = { 0.8f, 1.0f, 1.2f };
        private static readonly float[] GRILLE_SENS = { -1f, 1f };
        public const int ETATS_MOUVEMENT = 8 * 3 * 4 * 2 * 3;
        // Pour frapper et servir : où est la balle (grilles de 20 cm, 50 cm et 1 m).
        private static readonly float[] GRILLE_20CM = { 0.6f, 0.8f, 1.0f, 1.2f, 1.4f };
        private static readonly float[] GRILLE_50CM = { -0.5f, 0f, 0.5f };
        private static readonly float[] GRILLE_1M = { 1f, 2f };
        public const int ETATS_FRAPPE = 6 * 4 * 3 * 2;
        // Pour servir : où est la balle sur la largeur (grille de 50 cm dont
        // le centre de la table est le milieu d'une case : une balle à z = 0
        // ou à z = −0,0001 est dans la même case).
        private static readonly float[] GRILLE_SERVICE = { -0.75f, -0.25f, 0.25f, 0.75f };
        public const int ETATS_SERVICE = 5;

        // =====================================================================
        //  Actions : tout ce que son corps peut faire
        // =====================================================================
        // Bouger : elle choisit où envoyer sa raquette, en coordonnées « de ses
        // yeux » : une profondeur (grille régulière de 40 cm sur toute la zone
        // que son bras atteint) et un écart à la balle qu'elle voit, sur la
        // largeur et en hauteur (de tout près à 80 cm à côté). Rien ne lui dit
        // d'aller vers la balle : rester loin fait partie des choix.
        private static readonly float[] BOUGER_PROFONDEUR = { 0.8f, 1.2f, 1.6f, 2.0f };
        private static readonly float[] BOUGER_COTE = { -0.8f, -0.3f, -0.1f, 0f, 0.1f, 0.3f, 0.8f };
        private static readonly float[] BOUGER_HAUT = { -0.4f, -0.15f, 0f, 0.15f, 0.4f };
        public static readonly int ACTIONS_MOUVEMENT = BOUGER_PROFONDEUR.Length * BOUGER_COTE.Length * BOUGER_HAUT.Length;
        // Frapper ou servir : la vitesse donnée à la balle (m/s, grilles
        // régulières, vers l'avant comme vers l'arrière) et l'effet.
        private static readonly float[] AVANT = { -2f, 0f, 2f, 4f, 6f, 8f, 10f, 12f };
        private static readonly float[] HAUT = { -3f, -1.5f, 0f, 1.5f, 3f, 4.5f };
        private static readonly float[] COTE = { -2f, 0f, 2f };
        private static readonly float[] EFFET = { -150f, 0f, 150f };     // coupé, sans effet, lifté (rad/s)
        public static readonly int ACTIONS_COUP = AVANT.Length * HAUT.Length * COTE.Length * EFFET.Length;

        // =====================================================================
        //  Réglages de l'apprentissage
        // =====================================================================
        /// <summary>
        /// Importance du futur, par seconde : une récompense une seconde plus
        /// tard vaut 0,8 récompense maintenant. Par décision, γ = 0,8^(temps entre deux décisions).
        /// </summary>
        public const float GAMMA_SECONDE = 0.8f;
        /// <summary>
        /// λ des retours λ : la part de la récompense de fin de point qui
        /// remonte directement aux décisions qui l'ont amenée (0 : Q-learning
        /// à un pas ; 1 : Monte-Carlo).
        /// </summary>
        public const float LAMBDA = 0.8f;
        /// <summary>Pas d'apprentissage minimal (option -alphamin, pour un réglage fin en fin d'entraînement).</summary>
        public static float ALPHA_MIN = 0.02f;
        /// <summary>Exploration minimale (option -epsilonmin).</summary>
        public static float EPSILON_MIN = 0.03f;
        /// <summary>L'exploration diminue avec l'expérience (en nombre de points joués).</summary>
        public const float DECROISSANCE_EXPLORATION = 60000f;

        // Les trois tables : 0 = bouger, 1 = frapper, 2 = servir.
        public const int MOUVEMENT = 0, FRAPPE = 1, SERVICE = 2;
        private readonly float[][] _q =
        {
            new float[ETATS_MOUVEMENT * ACTIONS_MOUVEMENT],
            new float[ETATS_FRAPPE * ACTIONS_COUP],
            new float[ETATS_SERVICE * ACTIONS_COUP]
        };
        private readonly int[][] _n =
        {
            new int[ETATS_MOUVEMENT * ACTIONS_MOUVEMENT],
            new int[ETATS_FRAPPE * ACTIONS_COUP],
            new int[ETATS_SERVICE * ACTIONS_COUP]
        };
        private static readonly int[] ACTIONS = { ACTIONS_MOUVEMENT, ACTIONS_COUP, ACTIONS_COUP };

        /// <summary>Nombre de coups joués depuis le début de l'apprentissage.</summary>
        public long coups;
        /// <summary>Nombre de points vécus depuis le début de l'apprentissage.</summary>
        public long points;

        public float TailleKo
        {
            get
            {
                long n = 0;
                for (int t = 0; t < 3; t++) n += _q[t].Length + _n[t].Length;
                return n * 4L / 1024f;
            }
        }

        /// <summary>Nombre de déplacements appris (expérience du mouvement).</summary>
        public long Placements
        {
            get { long n = 0; int[] t = _n[MOUVEMENT]; for (int i = 0; i < t.Length; i++) n += t[i]; return n; }
        }

        public float Exploration { get { return Mathf.Max(EPSILON_MIN, Mathf.Exp(-points / DECROISSANCE_EXPLORATION)); } }

        // ---------------------------------------------------------------------------
        // Perception
        // ---------------------------------------------------------------------------

        private static int Case(float x, float[] grille)
        {
            int i = 0;
            while (i < grille.Length && x >= grille[i]) i++;
            return i;
        }

        /// <summary>
        /// Ce qu'elle voit pour bouger : la balle sur des grilles régulières et
        /// le sens de sa vitesse (vers elle ou non, vers le haut ou non, vers
        /// un côté ou l'autre).
        /// </summary>
        public static int EtatMouvement(Vector3 balle, Vector3 vitesse)
        {
            int s = Case(balle.x, GRILLE_LONGUEUR);
            s = s * 3 + Case(vitesse.x, GRILLE_SENS);
            s = s * 4 + Case(balle.y, GRILLE_HAUTEUR);
            s = s * 2 + (vitesse.y > 0f ? 1 : 0);
            s = s * 3 + Case(vitesse.z, GRILLE_SENS);
            return s;
        }

        /// <summary>Ce qu'elle voit au contact : où est la balle, et si elle monte.</summary>
        public static int EtatFrappe(Vector3 balle, Vector3 vitesse)
        {
            int s = Case(balle.y, GRILLE_20CM);
            s = s * 4 + Case(balle.z, GRILLE_50CM);
            s = s * 3 + Case(balle.x, GRILLE_1M);
            s = s * 2 + (vitesse.y > 0f ? 1 : 0);
            return s;
        }

        public static int EtatService(Vector3 balle) { return Case(balle.z, GRILLE_SERVICE); }

        /// <summary>Où envoyer la raquette : une profondeur, et un écart à la balle vue.</summary>
        public static Vector3 DecoderMouvement(int a, Vector3 balle)
        {
            float dy = BOUGER_HAUT[a % BOUGER_HAUT.Length]; a /= BOUGER_HAUT.Length;
            float dz = BOUGER_COTE[a % BOUGER_COTE.Length]; a /= BOUGER_COTE.Length;
            return new Vector3(BOUGER_PROFONDEUR[a], balle.y + dy, balle.z + dz);
        }

        public static CoupIA DecoderCoup(int a)
        {
            float effet = EFFET[a % EFFET.Length]; a /= EFFET.Length;
            float cote = COTE[a % COTE.Length]; a /= COTE.Length;
            float haut = HAUT[a % HAUT.Length]; a /= HAUT.Length;
            return new CoupIA(AVANT[a], haut, cote, effet);
        }

        // ---------------------------------------------------------------------------
        // Choisir et apprendre
        // ---------------------------------------------------------------------------

        /// <summary>
        /// Choix epsilon-glouton dans une table : le plus souvent la meilleure
        /// action connue, parfois une action au hasard pour découvrir.
        /// </summary>
        public int Choisir(int table, int etat, bool explorer, float epsilon)
        {
            int n = ACTIONS[table];
            if (explorer && Random.value < epsilon) return Random.Range(0, n);
            float[] q = _q[table];
            int debut = etat * n, meilleur = 0, egalites = 0;
            float max = float.NegativeInfinity;
            for (int a = 0; a < n; a++)
            {
                float v = q[debut + a];
                if (v > max) { max = v; meilleur = a; egalites = 1; }
                else if (v == max && Random.Range(0, ++egalites) == 0) meilleur = a;   // égalité : au hasard
            }
            return meilleur;
        }

        public float Valeur(int table, int etat, int action) { return _q[table][etat * ACTIONS[table] + action]; }

        public float ValeurMax(int table, int etat)
        {
            int n = ACTIONS[table], debut = etat * n;
            float[] q = _q[table];
            float max = float.NegativeInfinity;
            for (int a = 0; a < n; a++) if (q[debut + a] > max) max = q[debut + a];
            return max;
        }

        /// <summary>Q(s,a) ← Q(s,a) + α (cible − Q(s,a)), avec α = max(α_min, 1/(1+n)).</summary>
        public void Apprendre(int table, int etat, int action, float cible)
        {
            int i = etat * ACTIONS[table] + action;
            int nb = ++_n[table][i];
            float alpha = Mathf.Max(ALPHA_MIN, 1f / (1f + nb));
            _q[table][i] += alpha * (cible - _q[table][i]);
        }

        // ---------------------------------------------------------------------------
        // Sauvegarde
        // ---------------------------------------------------------------------------

        public string EnTexte()
        {
            CultureInfo c = CultureInfo.InvariantCulture;
            StringBuilder sb = new StringBuilder();
            sb.Append("CERVEAU_IA_LIBRE 6\n");
            sb.Append(coups).Append(' ').Append(points).Append('\n');
            for (int t = 0; t < 3; t++) { Ecrire(sb, _q[t], c); Ecrire(sb, _n[t]); }
            return sb.ToString();
        }

        public static CerveauIA DepuisTexte(string texte)
        {
            CultureInfo c = CultureInfo.InvariantCulture;
            string[] l = texte.Split('\n');
            if (l.Length < 8 || l[0].Trim() != "CERVEAU_IA_LIBRE 6") return null;   // ancien format : ignoré
            CerveauIA cv = new CerveauIA();
            string[] e = l[1].Split(' ');
            cv.coups = long.Parse(e[0], c);
            cv.points = long.Parse(e[1], c);
            for (int t = 0; t < 3; t++)
                if (!Lire(l[2 + 2 * t], cv._q[t], c) || !Lire(l[3 + 2 * t], cv._n[t])) return null;
            return cv;
        }

        private static bool Lire(string ligne, float[] t, CultureInfo c)
        {
            string[] v = ligne.Split(' ');
            if (v.Length != t.Length) return false;
            for (int i = 0; i < t.Length; i++) t[i] = float.Parse(v[i], c);
            return true;
        }

        private static bool Lire(string ligne, int[] t)
        {
            string[] v = ligne.Split(' ');
            if (v.Length != t.Length) return false;
            for (int i = 0; i < t.Length; i++) t[i] = int.Parse(v[i], CultureInfo.InvariantCulture);
            return true;
        }

        private static void Ecrire(StringBuilder sb, float[] t, CultureInfo c)
        {
            for (int i = 0; i < t.Length; i++) { if (i > 0) sb.Append(' '); sb.Append(t[i] == 0f ? "0" : t[i].ToString("0.####", c)); }
            sb.Append('\n');
        }

        private static void Ecrire(StringBuilder sb, int[] t)
        {
            for (int i = 0; i < t.Length; i++) { if (i > 0) sb.Append(' '); sb.Append(t[i]); }
            sb.Append('\n');
        }

        // --- Le cerveau du jeu : chargé une fois, gardé d'une partie à l'autre ---------

        private static readonly CerveauIA[] _jeux = new CerveauIA[ProfilsIA.Liste.Length];
        /// <summary>Vrai pour démarrer d'un cerveau vide (option -cerveauneuf).</summary>
        public static bool neuf;
        /// <summary>
        /// Vrai (par défaut) : seulement les cerveaux livrés avec le jeu. En
        /// match, l'IA n'apprend plus : elle joue ce qu'elle a appris à
        /// l'entraînement, comme au tournoi.
        /// </summary>
        public static bool livresSeulement = true;
        /// <summary>Dossier où lire les cerveaux à la place de ceux livrés (option -cerveaux).</summary>
        public static string dossier;

        public static string CheminSauvegarde(ProfilIA p)
        {
            return Path.Combine(Application.persistentDataPath, p.fichier);
        }

        /// <summary>Le cerveau de l'IA Polyvalente.</summary>
        public static CerveauIA Jeu { get { return Pour(0); } }

        /// <summary>
        /// Le cerveau utilisé en jeu par une IA : celui du dossier -cerveaux,
        /// sinon celui livré avec le jeu (déjà entraîné), sinon un cerveau vide.
        /// </summary>
        public static CerveauIA Pour(int index)
        {
            index = Mathf.Clamp(index, 0, _jeux.Length - 1);
            if (_jeux[index] != null) return _jeux[index];
            ProfilIA p = ProfilsIA.Liste[index];
            CerveauIA cv = null;
            if (!neuf)
            {
                try
                {
                    if (!string.IsNullOrEmpty(dossier))
                    {
                        string f = Path.Combine(dossier, p.ressource + ".txt");
                        if (File.Exists(f)) cv = DepuisTexte(File.ReadAllText(f));
                    }
                    else if (!livresSeulement && File.Exists(CheminSauvegarde(p)))
                        cv = DepuisTexte(File.ReadAllText(CheminSauvegarde(p)));
                }
                catch (System.Exception ex) { Debug.LogWarning("Cerveau non relu : " + ex.Message); }
                if (cv == null && string.IsNullOrEmpty(dossier))
                {
                    TextAsset livre = Resources.Load<TextAsset>(p.ressource);
                    if (livre != null) cv = DepuisTexte(livre.text);
                }
            }
            if (cv == null) cv = new CerveauIA();
            Debug.Log("CERVEAU " + p.id + " coups=" + cv.coups + " points=" + cv.points + " placements=" + cv.Placements);
            _jeux[index] = cv;
            return cv;
        }

        /// <summary>Oublie les cerveaux déjà chargés (après un entraînement dans l'éditeur).</summary>
        public static void Oublier()
        {
            for (int i = 0; i < _jeux.Length; i++) _jeux[i] = null;
        }

        /// <summary>Enregistre ce que les IA ont appris pendant la partie.</summary>
        public static void SauverJeu()
        {
            for (int i = 0; i < _jeux.Length; i++)
            {
                if (_jeux[i] == null) continue;
                try { File.WriteAllText(CheminSauvegarde(ProfilsIA.Liste[i]), _jeux[i].EnTexte()); }
                catch (System.Exception ex) { Debug.LogWarning("Cerveau non enregistré : " + ex.Message); }
            }
        }
    }

    /// <summary>
    /// Un joueur IA Libre : il relie le cerveau à un côté de la table. Il
    /// observe, agit, et transmet au cerveau les récompenses de l'arbitre.
    /// Il sert aussi bien dans le jeu que dans l'entraînement.
    /// C'est l'exemple complet d'une IA du jeu (voir JoueurIA).
    ///
    /// Apprentissage : Q(λ) (SARSA(λ) pour la Prudente), sur toutes ses
    /// décisions d'un point (bouger, frapper, servir). À la fin du point, la
    /// récompense de l'arbitre (+1 ou −1) remonte le fil des décisions par le
    /// retour λ (Sutton et Barto, chap. 12) :
    ///     G_k = r_k + γ [ (1 − λ) · V(s_k+1) + λ · G_k+1 ]
    ///     Q(s_k, a_k) ← Q(s_k, a_k) + α (G_k − Q(s_k, a_k))
    /// avec V = max Q (Q-learning) ou Q de l'action jouée ensuite (SARSA).
    /// Rien d'autre : on ne lui dit pas quand un coup est bon, ni à qui c'est
    /// le tour, ni où aller. Seule l'Attaquante reçoit en plus un bonus pour
    /// ses coups rapides ou liftés qui passent (sa spécialisation).
    /// </summary>
    public class AgentIA : JoueurIA
    {
        public readonly CerveauIA cerveau;

        // Le fil des décisions du point en cours.
        private struct Decision { public int table, etat, action; public float r; }
        private readonly List<Decision> _fil = new List<Decision>(256);
        // Spécialisation : bonus de son dernier coup, versé s'il passe (elle
        // rejoue) ou si elle gagne le point.
        private float _bonusDu;

        public AgentIA(CerveauIA cerveau, ProfilIA profil, int cote, float plan, float hauteurRepos)
        {
            this.cerveau = cerveau;
            this.profil = profil;
            this.cote = cote;
            this.plan = plan;
            this.hauteurRepos = hauteurRepos;
        }

        /// <summary>γ par décision : 0,8 par seconde, ramené au temps entre deux regards.</summary>
        private float Gamma { get { return Mathf.Pow(CerveauIA.GAMMA_SECONDE, profil.reaction); } }

        public override float TailleKo { get { return cerveau.TailleKo; } }
        public override float Exploration { get { return cerveau.Exploration; } }
        public override string Experience
        {
            get
            {
                return cerveau.points + " points · exploration " + (cerveau.Exploration * 100f).ToString("F0") +
                       " % · " + cerveau.Placements + " déplacements appris";
            }
        }
        public override string Sauvegarder() { return cerveau.EnTexte(); }

        /// <summary>Une décision : choisie par ε-glouton, retenue pour la fin du point.</summary>
        private int Decider(int table, int etat, float epsilon)
        {
            int a = cerveau.Choisir(table, etat, apprendre, epsilon);
            if (apprendre)
            {
                if (_fil.Count > 2000) _fil.RemoveAt(0);   // garde-fou (un point ne dure pas si longtemps)
                _fil.Add(new Decision { table = table, etat = etat, action = a });
            }
            return a;
        }

        /// <summary>Ajoute une récompense à la dernière décision prise.</summary>
        private void Recevoir(float r)
        {
            if (r == 0f || _fil.Count == 0) return;
            Decision d = _fil[_fil.Count - 1];
            d.r += r;
            _fil[_fil.Count - 1] = d;
        }

        /// <summary>Elle regarde la balle et choisit où envoyer sa raquette.</summary>
        protected override Vector3 Placer(Vector3 balle, Vector3 vitesse, Vector3 raquette)
        {
            // Une raquette qui change d'avis à chaque regard ne toucherait
            // jamais la balle : elle explore moins souvent quand elle bouge.
            int a = Decider(CerveauIA.MOUVEMENT, CerveauIA.EtatMouvement(balle, vitesse), cerveau.Exploration / 3f);
            return CerveauIA.DecoderMouvement(a, balle);
        }

        /// <summary>La balle touche sa raquette : le coup à jouer.</summary>
        protected override CoupIA ChoisirCoup(Vector3 balle, Vector3 vitesse)
        {
            Recevoir(_bonusDu);          // elle rejoue : son coup précédent est passé
            _bonusDu = 0f;
            int a = Decider(CerveauIA.FRAPPE, CerveauIA.EtatFrappe(balle, vitesse), cerveau.Exploration);
            CoupIA c = CerveauIA.DecoderCoup(a);
            cerveau.coups++;
            // Spécialisation (Attaquante) : un bonus de récompense pour un coup
            // rapide vers l'adversaire ou lifté, s'il passe. Aucun coup n'est interdit.
            _bonusDu = profil.bonusAttaque * (Mathf.Clamp01(c.avant / VITESSE_COUP_MAX) + (c.lift > 0f ? 0.5f : 0f));
            return c;
        }

        /// <summary>C'est à elle de servir.</summary>
        protected override CoupIA ChoisirService(Vector3 balle)
        {
            _fil.Clear();
            _bonusDu = 0f;
            int a = Decider(CerveauIA.SERVICE, CerveauIA.EtatService(balle), cerveau.Exploration);
            cerveau.coups++;
            return CerveauIA.DecoderCoup(a);
        }

        /// <summary>
        /// Fin du point : la récompense de l'arbitre (+1 gagné, −1 perdu)
        /// remonte toutes les décisions du point (retour λ). On ne lui dit pas pourquoi.
        /// </summary>
        protected override void Recompense(bool gagne)
        {
            if (apprendre && _fil.Count > 0)
            {
                Recevoir(gagne ? 1f + _bonusDu : -1f);
                float g = Gamma, l = CerveauIA.LAMBDA;
                int n = _fil.Count;
                Decision d = _fil[n - 1];
                float G = d.r;                                   // dernière décision : la fin du point
                cerveau.Apprendre(d.table, d.etat, d.action, G);
                for (int k = n - 2; k >= 0; k--)
                {
                    Decision s = _fil[k + 1];
                    float v = profil.sarsa ? cerveau.Valeur(s.table, s.etat, s.action) : cerveau.ValeurMax(s.table, s.etat);
                    d = _fil[k];
                    G = d.r + g * ((1f - l) * v + l * G);
                    cerveau.Apprendre(d.table, d.etat, d.action, G);
                }
            }
            _fil.Clear();
            _bonusDu = 0f;
        }

        /// <summary>Le service est à rejouer (let) : on oublie le point en cours.</summary>
        protected override void Rejouer()
        {
            _fil.Clear();
            _bonusDu = 0f;
        }
    }

    /// <summary>
    /// Le partenaire d'entraînement « style humain » : un robot lanceur qui
    /// fait partie de l'ENVIRONNEMENT, pas de l'IA. Il se place grâce au
    /// simulateur (comme l'aide du joueur humain) et frappe exactement comme
    /// un joueur humain du jeu (visée assistée de ControleurJoueur : coups
    /// visés à 8 m/s liftés, smashs, partout sur la table). L'IA ne voit que
    /// les balles qu'il renvoie : elle reste sans modèle. Il sert à
    /// l'entraînement en ligue et à la mesure « contre le style humain » du tournoi.
    /// </summary>
    public class PartenaireEntrainement : JoueurIA
    {
        /// <summary>État complet de la balle (avec l'effet), donné par l'environnement à chaque pas.</summary>
        public static EtatBalle balle;
        public static readonly ProfilIA PROFIL = new ProfilIA
        {
            id = "lanceur", nom = "Partenaire style humain", reaction = 0.05f,
            description = "Robot lanceur de l'environnement : frappe comme un joueur humain."
        };

        public PartenaireEntrainement(int cote, float plan, float haut)
        {
            profil = PROFIL;
            this.cote = cote;
            this.plan = plan;
            hauteurRepos = haut;
            bruit = 0f;                    // l'imprécision est celle du coup humain
            apprendre = false;
        }

        private float S { get { return cote == 0 ? -1f : 1f; } }

        protected override Vector3 Placer(Vector3 b, Vector3 v, Vector3 raquette)
        {
            Vector3 point; float t;
            if (v.x > 0f && SimulateurBalle.PredireInterception(balle, cote, ConfigJeu.X_RAQUETTE, out point, out t))
                return new Vector3(S * point.x, point.y, point.z);
            return new Vector3(plan, hauteurRepos, 0f);
        }

        protected override CoupIA ChoisirCoup(Vector3 b, Vector3 v)
        {
            // Comme ControleurJoueur.CalculerFrappe, avec une direction tenue au hasard.
            bool smash = Random.value < 0.25f;
            float pousse = Random.Range(-1f, 1f);
            Coup coup = new Coup
            {
                z = Mathf.Clamp(Random.Range(-1f, 1f) * 0.55f, -0.62f, 0.62f),
                profondeur = (smash ? 0.78f : 0.64f) + pousse * 0.14f,
                vitesse = (smash ? 12.5f : 8f) + pousse * 1.2f,
                lift = smash ? 80f : 130f
            };
            float dispersion = (smash ? 0.07f : 0.03f) * 2.2f;
            Vector3 vw, ww;
            ControleurJoueur.Tirer(new Vector3(S * b.x, b.y, b.z), cote, coup, dispersion, out vw, out ww);
            return EnCoup(vw, coup.lift);
        }

        protected override CoupIA ChoisirService(Vector3 b)
        {
            Coup coup = new Coup { z = Random.Range(-0.5f, 0.5f), profondeur = 0.75f, lift = 60f };
            Vector3 vw, ww;
            ControleurJoueur.Servir(new Vector3(S * b.x, b.y, b.z), cote, coup, 0.03f, out vw, out ww);
            return EnCoup(vw, coup.lift);
        }

        private CoupIA EnCoup(Vector3 vMonde, float lift)
        {
            return new CoupIA(-S * vMonde.x, vMonde.y, vMonde.z, lift);
        }

        protected override void Recompense(bool gagne) { }
    }

    /// <summary>
    /// L'environnement d'entraînement (comme un « gym » en apprentissage par
    /// renforcement) : des milliers de points joués très vite, sans image,
    /// l'IA Libre contre elle-même. L'environnement, lui, connaît la
    /// physique et les règles (ce sont les mêmes que dans le jeu) ; l'IA
    /// n'en voit que les observations et les récompenses.
    /// Lancement : PingPongIA.x86_64 -batchmode -nographics -entrainer 60000
    ///             [-sortie cerveau.txt] [-courbe courbe.csv] [-continuer fichier]
    /// </summary>
    public static class EntrainementIA
    {
        public static int points;
        public static string sortie = "cerveau_ia_libre.txt";
        public static string courbe = "courbe_apprentissage.csv";
        public static string depart;
        /// <summary>IA déjà entraînées contre lesquelles elle joue la moitié des points (option -adversaires a,b).</summary>
        public static string[] adversaires;
        /// <summary>Sauvegarde du cerveau tous les N points (option -etapes N) : sortie.N</summary>
        public static int etapes;
        /// <summary>Profil entraîné (option -profil id).</summary>
        public static int profil;
        /// <summary>Points joués par rencontre dans le tournoi (option -tournoi N).</summary>
        public static int tournoi;

        private class Stats
        {
            public int points, services, servicesBons, balles, touchees, frappes, frappesBonnes, echanges, volees;
        }

        public static void Lancer()
        {
            ProfilIA pr = ProfilsIA.Profil(profil);
            bool libre = pr.creer == null;   // l'IA Libre (Q-learning) ou une IA ajoutée
            string texteDepart = !string.IsNullOrEmpty(depart) && File.Exists(depart) ? File.ReadAllText(depart) : null;
            CerveauIA c = null;
            if (libre)
            {
                if (texteDepart != null) c = CerveauIA.DepuisTexte(texteDepart);
                if (c == null) c = new CerveauIA();
            }
            Debug.Log("ENTRAINEMENT profil=" + pr.id + " points=" + points);

            // Elle joue contre elle-même : un joueur de chaque côté.
            float plan = ConfigJeu.X_RAQUETTE, haut = ConfigJeu.Y_RAQUETTE_REPOS;
            JoueurIA[] ag =
            {
                ProfilsIA.CreerJoueur(profil, 0, plan, haut, c, false),
                ProfilsIA.CreerJoueur(profil, 1, plan, haut, c, false)
            };
            if (!libre && texteDepart != null) { ag[0].Charger(texteDepart); ag[1].Charger(texteDepart); }
            // Adversaires figés (option -adversaires a,b) : la moitié des points,
            // elle joue contre l'une de ces IA déjà entraînées, qui n'apprend
            // plus. Pour elle, l'adversaire fait partie de l'environnement.
            var figes = new List<JoueurIA[]>();
            // Ligue du profil (Réactive) : d'abord contre elle-même, puis, à partir
            // de la moitié de l'entraînement, aussi contre les IA figées.
            int debutLigue = 0;
            if (adversaires == null && !string.IsNullOrEmpty(pr.adversaires))
            {
                adversaires = pr.adversaires.Split(',');
                debutLigue = points / 2;
            }
            if (adversaires != null)
            {
                bool livres = CerveauIA.livresSeulement;
                CerveauIA.livresSeulement = true;
                foreach (string id in adversaires)
                {
                    if (id.Trim() == "lanceur")
                    {
                        figes.Add(new JoueurIA[] { new PartenaireEntrainement(0, plan, haut), new PartenaireEntrainement(1, plan, haut) });
                        Debug.Log("ENTRAINEMENT adversaire fige : partenaire style humain");
                        continue;
                    }
                    int k = ProfilsIA.Index(id.Trim());
                    if (k < 0) continue;
                    CerveauIA ck = ProfilsIA.Liste[k].creer == null ? CerveauIA.Pour(k) : null;
                    JoueurIA[] paire = { ProfilsIA.CreerJoueur(k, 0, plan, haut, ck), ProfilsIA.CreerJoueur(k, 1, plan, haut, ck) };
                    paire[0].apprendre = paire[1].apprendre = false;
                    figes.Add(paire);
                    Debug.Log("ENTRAINEMENT adversaire fige : " + id.Trim());
                }
                CerveauIA.livresSeulement = livres;
            }
            JoueurIA[] seule = ag;
            CultureInfo ci = CultureInfo.InvariantCulture;
            StringBuilder csv = new StringBuilder(
                "points;exploration;services_reussis_pct;balles_touchees_pct;coups_dans_la_table_pct;echange_moyen;volees_pct;placements\n");
            Stats st = new Stats();
            System.Diagnostics.Stopwatch montre = System.Diagnostics.Stopwatch.StartNew();
            int serveur = 0;
            for (int n = 1; n <= points; n++)
            {
                if (((n - 1) / 2) % 2 == 1) serveur = 1; else serveur = 0;   // deux services chacun
                ag = seule;
                if (figes.Count > 0 && n > debutLigue && Random.value < 0.5f)
                {
                    JoueurIA[] f = figes[Random.Range(0, figes.Count)];
                    ag = Random.value < 0.5f ? new[] { seule[0], f[1] } : new[] { f[0], seule[1] };
                }
                JouerPoint(ag, serveur, st);
                if (c != null) c.points++;
                if (etapes > 0 && n % etapes == 0 && n < points)
                {
                    string etape = seule[0].Sauvegarder();
                    if (etape != null) File.WriteAllText(sortie + "." + n, etape);
                }
                if (n % 1000 == 0)
                {
                    csv.Append(n).Append(';')
                       .Append((seule[0].Exploration * 100f).ToString("F1", ci)).Append(';')
                       .Append(Pct(st.servicesBons, st.services, ci)).Append(';')
                       .Append(Pct(st.touchees, st.balles, ci)).Append(';')
                       .Append(Pct(st.frappesBonnes, st.frappes, ci)).Append(';')
                       .Append(((float)st.echanges / Mathf.Max(1, st.points)).ToString("F2", ci)).Append(';')
                       .Append(Pct(st.volees, st.points, ci)).Append(';')
                       .Append(c != null ? c.Placements : 0).Append('\n');
                    Debug.Log("ENTRAINEMENT " + n + " pts, " + montre.Elapsed.TotalSeconds.ToString("F0") +
                              " s : services " + Pct(st.servicesBons, st.services, ci) + " %, touchées " +
                              Pct(st.touchees, st.balles, ci) + " %, dans la table " + Pct(st.frappesBonnes, st.frappes, ci) +
                              " %, échange " + ((float)st.echanges / Mathf.Max(1, st.points)).ToString("F2", ci) +
                              ", volées " + Pct(st.volees, st.points, ci) + " % des points");
                    st = new Stats();
                }
            }
            string memoire = seule[0].Sauvegarder();
            if (memoire != null) File.WriteAllText(sortie, memoire);
            File.WriteAllText(courbe, csv.ToString());
            Debug.Log("ENTRAINEMENT_FINI " + sortie + " " + courbe);
        }

        private static string Pct(int a, int b, CultureInfo ci)
        {
            return (100f * a / Mathf.Max(1, b)).ToString("F1", ci);
        }

        // -------------------------------------------------------------------
        //  Tournoi : quelle IA est la plus performante ?
        // -------------------------------------------------------------------

        /// <summary>Poids du taux de victoire dans le score (le reste va au temps de réaction).</summary>
        public const float POIDS_VICTOIRE = 0.7f;

        /// <summary>
        /// Chaque IA rencontre chacune des autres sur N points (moitié des
        /// points de chaque côté, services alternés), sans apprendre ni
        /// explorer : on mesure ce qu'elle sait. Pour chaque IA : taux de
        /// points gagnés, temps de décision, temps de réaction (intervalle
        /// entre deux regards + décision), taille de son cerveau, puis le
        /// score de compromis :
        ///   score = 0,7 × taux de victoire + 0,3 × (réaction la plus rapide / sa réaction)
        /// Lancement : PingPongIA.x86_64 -batchmode -nographics -tournoi 3000
        ///             [-cerveaux dossier] [-sortie tournoi.csv]
        /// </summary>
        public static void Tournoi()
        {
            CerveauIA.livresSeulement = true;
            int n = ProfilsIA.Liste.Length;
            // Le cerveau de chaque IA Libre (les IA ajoutées rechargent leur propre mémoire).
            CerveauIA[] cv = new CerveauIA[n];
            for (int i = 0; i < n; i++) cv[i] = ProfilsIA.Liste[i].creer == null ? CerveauIA.Pour(i) : null;
            float[] tailleKo = new float[n];

            int[] gagnes = new int[n], joues = new int[n], gagnants = new int[n], fautes = new int[n];
            long[] frappes = new long[n], liftees = new long[n];
            double[] vitesse = new double[n];
            long[] decisions = new long[n];
            double[] ms = new double[n], msMax = new double[n];
            int[,] duel = new int[n, n];
            // Situations : par hauteur de balle à la frappe, combien de frappes, de coups gagnants, de fautes.
            int H = JoueurIA.HAUTEURS;
            long[,] sitFrappes = new long[n, H], sitGagnants = new long[n, H], sitFautes = new long[n, H];
            CultureInfo ci = CultureInfo.InvariantCulture;
            StringBuilder csv = new StringBuilder("# rencontres\nia_a;ia_b;points;gagnes_a;gagnes_b;victoire_a_pct;echange_moyen\n");
            float plan = ConfigJeu.X_RAQUETTE, haut = ConfigJeu.Y_RAQUETTE_REPOS;
            System.Diagnostics.Stopwatch montre = System.Diagnostics.Stopwatch.StartNew();
            Random.InitState(12345);

            for (int a = 0; a < n; a++)
            {
                for (int b = a + 1; b < n; b++)
                {
                    int ga = 0, gb = 0;
                    Stats st = new Stats();
                    // Un joueur par IA et par côté, gardé pendant toute la rencontre.
                    JoueurIA[] ab = { ProfilsIA.CreerJoueur(a, 0, plan, haut, cv[a]), ProfilsIA.CreerJoueur(b, 1, plan, haut, cv[b]) };
                    JoueurIA[] ba = { ProfilsIA.CreerJoueur(b, 0, plan, haut, cv[b]), ProfilsIA.CreerJoueur(a, 1, plan, haut, cv[a]) };
                    foreach (JoueurIA j in new[] { ab[0], ab[1], ba[0], ba[1] }) j.apprendre = false;
                    tailleKo[a] = ab[0].TailleKo;
                    tailleKo[b] = ab[1].TailleKo;
                    for (int k = 0; k < tournoi; k++)
                    {
                        // Moitié des points de chaque côté de la table.
                        bool inverse = k >= tournoi / 2;
                        int ia0 = inverse ? b : a, ia1 = inverse ? a : b;
                        JoueurIA[] ag = inverse ? ba : ab;
                        int serveur = (k / 2) % 2;
                        int g = -1;
                        for (int essai = 0; essai < 5 && g < 0; essai++) g = Echange(ag, serveur, st);
                        if (g < 0) continue;
                        st.points++;
                        int vainqueur = g == 0 ? ia0 : ia1, perdant = g == 0 ? ia1 : ia0;
                        if (vainqueur == a) ga++; else gb++;
                        gagnes[vainqueur]++;
                        joues[a]++; joues[b]++;
                        if (_dernier == g) gagnants[vainqueur]++; else fautes[perdant]++;
                        int hDernier = _dernier >= 0 && _dernier < 2 ? ag[_dernier].derniereHauteur : -1;
                        if (hDernier >= 0)
                        {
                            if (_dernier == g) sitGagnants[vainqueur, hDernier]++; else sitFautes[perdant, hDernier]++;
                        }
                    }
                    // Mesures de la rencontre, pour chaque joueur.
                    foreach (JoueurIA j in new[] { ab[0], ab[1], ba[0], ba[1] })
                    {
                        int id = j.profil == ProfilsIA.Liste[a] ? a : b;
                        decisions[id] += j.decisions;
                        ms[id] += j.msTotal;
                        if (j.msMax > msMax[id]) msMax[id] = j.msMax;
                        frappes[id] += j.frappes;
                        liftees[id] += j.frappesLiftees;
                        vitesse[id] += j.vitesseTotale;
                        for (int h = 0; h < H; h++) sitFrappes[id, h] += j.frappesParHauteur[h];
                    }
                    duel[a, b] = ga; duel[b, a] = gb;
                    csv.Append(ProfilsIA.Liste[a].id).Append(';').Append(ProfilsIA.Liste[b].id).Append(';')
                       .Append(ga + gb).Append(';').Append(ga).Append(';').Append(gb).Append(';')
                       .Append(Pct(ga, ga + gb, ci)).Append(';')
                       .Append(((float)st.echanges / Mathf.Max(1, st.points)).ToString("F2", ci)).Append('\n');
                    Debug.Log("TOURNOI " + ProfilsIA.Liste[a].id + " " + ga + " - " + gb + " " + ProfilsIA.Liste[b].id +
                              " (" + montre.Elapsed.TotalSeconds.ToString("F0") + " s)");
                }
            }

            // Score de compromis entre victoire et temps de réaction.
            float[] victoire = new float[n], reaction = new float[n], score = new float[n];
            float plusRapide = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                victoire[i] = (float)gagnes[i] / Mathf.Max(1, joues[i]);
                float decision = (float)(ms[i] / System.Math.Max(1L, decisions[i]));
                reaction[i] = ProfilsIA.Liste[i].reaction * 1000f + decision;
                plusRapide = Mathf.Min(plusRapide, reaction[i]);
            }
            int meilleure = 0;
            for (int i = 0; i < n; i++)
            {
                score[i] = POIDS_VICTOIRE * victoire[i] + (1f - POIDS_VICTOIRE) * plusRapide / reaction[i];
                if (score[i] > score[meilleure]) meilleure = i;
            }

            csv.Append("# classement\nia;algorithme;victoire_pct;coups_gagnants;fautes;decision_ms_moy;decision_ms_max;" +
                       "intervalle_ms;reaction_ms;cerveau_ko;vitesse_coups_kmh;coups_liftes_pct;score\n");
            for (int i = 0; i < n; i++)
            {
                ProfilIA p = ProfilsIA.Liste[i];
                csv.Append(p.id).Append(';').Append(p.creer != null ? "ajoutee" : p.sarsa ? "SARSA(λ)" : "Q(λ)")
                   .Append(p.creer == null && p.bonusAttaque > 0f ? "+bonus attaque" : "")
                   .Append(p.creer == null && !string.IsNullOrEmpty(p.adversaires) ? "+ligue" : "")
                   .Append(';').Append((victoire[i] * 100f).ToString("F1", ci))
                   .Append(';').Append(gagnants[i]).Append(';').Append(fautes[i])
                   .Append(';').Append((ms[i] / System.Math.Max(1L, decisions[i])).ToString("F4", ci))
                   .Append(';').Append(msMax[i].ToString("F3", ci))
                   .Append(';').Append((p.reaction * 1000f).ToString("F0", ci))
                   .Append(';').Append(reaction[i].ToString("F3", ci))
                   .Append(';').Append(tailleKo[i].ToString("F0", ci))
                   .Append(';').Append((vitesse[i] / System.Math.Max(1L, frappes[i]) * 3.6).ToString("F1", ci))
                   .Append(';').Append((100.0 * liftees[i] / System.Math.Max(1L, frappes[i])).ToString("F1", ci))
                   .Append(';').Append(score[i].ToString("F4", ci)).Append('\n');
                Debug.Log("CLASSEMENT " + p.id + " victoire=" + (victoire[i] * 100f).ToString("F1", ci) +
                          "% reaction=" + reaction[i].ToString("F3", ci) + "ms score=" + score[i].ToString("F4", ci));
            }
            csv.Append("# situations\nia;hauteur;frappes;coups_gagnants;fautes;gagnants_pct;fautes_pct\n");
            for (int i = 0; i < n; i++)
                for (int h = 0; h < H; h++)
                    csv.Append(ProfilsIA.Liste[i].id).Append(';').Append(h).Append(';').Append(sitFrappes[i, h])
                       .Append(';').Append(sitGagnants[i, h]).Append(';').Append(sitFautes[i, h])
                       .Append(';').Append((100.0 * sitGagnants[i, h] / System.Math.Max(1L, sitFrappes[i, h])).ToString("F2", ci))
                       .Append(';').Append((100.0 * sitFautes[i, h] / System.Math.Max(1L, sitFrappes[i, h])).ToString("F2", ci))
                       .Append('\n');
            // Contre le style humain : chaque IA contre le partenaire d'entraînement
            // (frappe d'un joueur humain du jeu), moitié des points de chaque côté.
            csv.Append("# contre_style_humain\nia;points;gagnes;victoire_pct;echange_moyen\n");
            for (int i = 0; i < n; i++)
            {
                int g = 0, total = 0;
                Stats sh = new Stats();
                JoueurIA[] ia = { ProfilsIA.CreerJoueur(i, 0, plan, haut, cv[i]), ProfilsIA.CreerJoueur(i, 1, plan, haut, cv[i]) };
                ia[0].apprendre = ia[1].apprendre = false;
                for (int k = 0; k < tournoi; k++)
                {
                    int c = k < tournoi / 2 ? 0 : 1;
                    JoueurIA[] ag = c == 0 ? new[] { ia[0], (JoueurIA)new PartenaireEntrainement(1, plan, haut) }
                                           : new[] { (JoueurIA)new PartenaireEntrainement(0, plan, haut), ia[1] };
                    int r = -1;
                    for (int essai = 0; essai < 5 && r < 0; essai++) r = Echange(ag, (k / 2) % 2, sh);
                    if (r < 0) continue;
                    sh.points++;
                    total++;
                    if (r == c) g++;
                }
                csv.Append(ProfilsIA.Liste[i].id).Append(';').Append(total).Append(';').Append(g).Append(';')
                   .Append(Pct(g, total, ci)).Append(';')
                   .Append(((float)sh.echanges / Mathf.Max(1, sh.points)).ToString("F2", ci)).Append('\n');
                Debug.Log("STYLE_HUMAIN " + ProfilsIA.Liste[i].id + " " + Pct(g, total, ci) + " %");
            }
            csv.Append("# plus_performante;").Append(ProfilsIA.Liste[meilleure].id).Append('\n');
            File.WriteAllText(sortie, csv.ToString());
            Debug.Log("TOURNOI_FINI meilleure=" + ProfilsIA.Liste[meilleure].id + " " + sortie);
        }

        /// <summary>Qui a frappé en dernier dans le dernier échange (pour le tournoi).</summary>
        private static int _dernier;



        /// <summary>
        /// Un point complet, avec les mêmes règles que l'arbitre du jeu et la
        /// même façon de déplacer les raquettes et de détecter la frappe.
        /// </summary>
        private static void JouerPoint(JoueurIA[] ag, int serveur, Stats st)
        {
            for (int essai = 0; essai < 5; essai++)   // un let fait rejouer le service
            {
                int r = Echange(ag, serveur, st);
                if (r >= 0)
                {
                    st.points++;
                    return;
                }
            }
        }

        /// <summary>Renvoie le gagnant, ou -1 si le service est à rejouer.</summary>
        private static int Echange(JoueurIA[] ag, int serveur, Stats st)
        {
            const float DT = SimulateurBalle.DT;
            Vector3[] raq = { ag[0].Repos, ag[1].Repos };
            Vector3[] vit = { Vector3.zero, Vector3.zero };
            Vector3[] cible = { raq[0], raq[1] };
            float[] chrono = { 0f, 0f };

            float s = ConfigJeu.Signe(serveur);
            Vector3 depart = raq[serveur] + new Vector3(-s * 0.10f, 0.10f, 0f);
            EtatBalle e = new EtatBalle();
            e.p = depart;
            ag[serveur].Servir(depart, out e.v, out e.w);
            e.w = Vector3.ClampMagnitude(e.w, ConfigJeu.EFFET_MAX);
            st.services++;

            int dernier = serveur, phase = 1, attente = -1;
            bool filet = false;
            float t = 0f;
            int gagnant = -2;

            for (int pas = 0; pas < 4000 && gagnant == -2; pas++)
            {
                Vector3 avant = e.p;
                Vector3 contact;
                TypeContact type = SimulateurBalle.Pas(ref e, DT, out contact);
                t += DT;
                int receveur = 1 - dernier;

                // --- Arbitre (mêmes règles que GestionnaireMatch) ---
                if (type == TypeContact.Filet) filet = true;
                else if (type == TypeContact.Table)
                {
                    int cote = ConfigJeu.CoteDe(contact.x);
                    if (phase == 1)
                    {
                        if (cote == serveur) phase = 2; else gagnant = receveur;
                    }
                    else if (attente < 0)
                    {
                        if (cote == receveur)
                        {
                            if (phase == 2 && filet) return Let(ag);
                            if (phase == 2) st.servicesBons++; else st.frappesBonnes++;
                            attente = receveur;
                            phase = 0;
                            st.balles++;
                        }
                        else gagnant = receveur;
                    }
                    else gagnant = dernier;     // deuxième rebond
                }
                else if (type == TypeContact.Sol)
                {
                    gagnant = attente >= 0 ? dernier : receveur;
                }
                if (gagnant == -2 && (t > 7f || Mathf.Abs(e.p.x) > 7f || Mathf.Abs(e.p.z) > 6f))
                    gagnant = attente >= 0 ? dernier : receveur;
                if (gagnant != -2) break;

                // --- Les agents regardent et bougent leur raquette ---
                PartenaireEntrainement.balle = e;
                for (int i = 0; i < 2; i++)
                {

                    chrono[i] += DT;
                    if (chrono[i] >= ag[i].profil.reaction - 1e-5f)
                    {
                        chrono[i] = 0f;
                        cible[i] = ag[i].Observer(e.p, e.v, raq[i]);   // elle regarde toujours, sans savoir à qui c'est le tour
                    }
                    Deplacer(ref raq[i], ref vit[i], cible[i], i, DT);
                }

                // --- Contact raquette-balle (même test que PhysiqueBalle) ---
                // Aucune règle ne protège l'IA : la raquette de celui qui n'a pas
                // frappé en dernier touche la balle dès qu'elle est à sa portée.
                // Si la balle n'a pas encore rebondi chez lui, c'est une volée :
                // l'arbitre donne le point à l'adversaire.
                {
                    int i = 1 - dernier;
                    Vector3 seg = e.p - avant;
                    float l2 = seg.sqrMagnitude;
                    float f = l2 > 1e-8f ? Mathf.Clamp01(Vector3.Dot(raq[i] - avant, seg) / l2) : 0f;
                    Vector3 proche = avant + seg * f;
                    if ((proche - raq[i]).sqrMagnitude <= ConfigJeu.PORTEE_RAQUETTE * ConfigJeu.PORTEE_RAQUETTE)
                    {
                        e.p = proche;
                        bool volee = attente != i;
                        ag[i].Frapper(e.p, e.v, out e.v, out e.w);
                        e.w = Vector3.ClampMagnitude(e.w, ConfigJeu.EFFET_MAX);
                        dernier = i;
                        if (volee)
                        {
                            st.volees++;
                            gagnant = 1 - i;
                            break;
                        }
                        attente = -1;
                        filet = false;
                        phase = 0;
                        t = 0f;
                        st.touchees++;
                        st.frappes++;
                        st.echanges++;
                    }
                }
            }
            if (gagnant < 0) gagnant = 1 - dernier;
            _dernier = dernier;
            ag[0].FinPoint(gagnant == 0);
            ag[1].FinPoint(gagnant == 1);
            return gagnant;
        }

        private static int Let(JoueurIA[] ag)
        {
            ag[0].Annuler();
            ag[1].Annuler();
            return -1;
        }

        /// <summary>Même loi de mouvement que <see cref="Raquette"/>.</summary>
        private static void Deplacer(ref Vector3 pos, ref Vector3 vit, Vector3 cible, int cote, float dt)
        {
            float s = ConfigJeu.Signe(cote);
            cible.x = s * Mathf.Clamp(cible.x * s, ConfigJeu.X_RAQUETTE_MIN, ConfigJeu.X_RAQUETTE_MAX);
            cible.y = Mathf.Clamp(cible.y, ConfigJeu.Y_RAQUETTE_MIN, ConfigJeu.Y_RAQUETTE_MAX);
            cible.z = Mathf.Clamp(cible.z, -ConfigJeu.Z_RAQUETTE_MAX, ConfigJeu.Z_RAQUETTE_MAX);
            Vector3 voulue = Vector3.ClampMagnitude((cible - pos) * 14f, JoueurIA.VITESSE);
            vit = Vector3.MoveTowards(vit, voulue, 30f * dt);
            pos += vit * dt;
        }
    }
}
