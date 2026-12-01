using UnityEngine;

namespace PingPongIA
{
    /// <summary>
    /// Un coup choisi par une IA, dans SON repère (voir <see cref="JoueurIA"/>) :
    /// la vitesse donnée à la balle (m/s) et son effet.
    /// </summary>
    public struct CoupIA
    {
        /// <summary>Vitesse vers l'adversaire (m/s, positive = vers le filet).</summary>
        public float avant;
        /// <summary>Vitesse vers le haut (m/s, négative = vers le bas).</summary>
        public float haut;
        /// <summary>Vitesse sur le côté (m/s).</summary>
        public float cote;
        /// <summary>Effet (rad/s) : positif = lifté, négatif = coupé, 0 = sans effet.</summary>
        public float lift;

        public CoupIA(float avant, float haut, float cote, float lift)
        {
            this.avant = avant; this.haut = haut; this.cote = cote; this.lift = lift;
        }
    }

    // =========================================================================
    //  JoueurIA — CE QUE TOUTE IA DU JEU DOIT FAIRE
    // =========================================================================
    //
    //  Pour ajouter une IA : créer une classe qui hérite de JoueurIA (modèle :
    //  IAModele.cs), puis la déclarer dans ProfilsIA.Liste (IALibre.cs). Elle
    //  est alors jouable dans le menu, entraînable et présente au tournoi.
    //
    //  Règle du projet : l'IA doit être SANS MODÈLE (model-free). Elle ne voit
    //  que ce qu'on lui passe ci-dessous et la récompense de fin de point. Elle
    //  ne doit PAS utiliser SimulateurBalle, ConfigJeu (dimensions), ni
    //  GestionnaireMatch (règles, tour de jeu), ni écrire de règles à la main
    //  (« si c'est mon tour… », « attendre le rebond… ») : elle apprend tout.
    //  Toutes les actions doivent lui rester permises.
    //
    //  Repère de l'IA (le même des deux côtés de la table) :
    //    x = distance au filet, positive de son côté (sa raquette est vers
    //        x = 1,57 m au repos) ; négative = la balle est chez l'adversaire ;
    //    y = hauteur au-dessus du sol (m) ;
    //    z = position sur la largeur (m).
    //  Une vitesse de balle avec vx < 0 s'éloigne d'elle, vx > 0 arrive vers elle.
    //
    //  L'environnement (cette classe, le jeu, l'entraînement) se charge du
    //  reste, de la même façon pour toutes les IA : temps de réaction, vitesse
    //  de la raquette, imprécision du geste, mesures du profilage.
    // =========================================================================
    public abstract class JoueurIA
    {
        // ---------------------------------------------------------------------
        //  À ÉCRIRE dans chaque IA
        // ---------------------------------------------------------------------

        /// <summary>
        /// Appelé à chaque regard sur la balle (toutes les <c>profil.reaction</c>
        /// secondes), pendant tout l'échange. Elle voit la balle (position,
        /// vitesse) et sa propre raquette (son corps). Renvoie où mettre la
        /// raquette, dans le repère de l'IA.
        /// </summary>
        protected abstract Vector3 Placer(Vector3 balle, Vector3 vitesse, Vector3 raquette);

        /// <summary>Appelé quand la balle touche la raquette : le coup à jouer.</summary>
        protected abstract CoupIA ChoisirCoup(Vector3 balle, Vector3 vitesse);

        /// <summary>Appelé quand c'est à elle de servir (la balle est dans sa main).</summary>
        protected abstract CoupIA ChoisirService(Vector3 balle);

        /// <summary>
        /// Fin du point (fin de l'épisode) : la seule récompense, +1 si
        /// <paramref name="gagne"/>, -1 sinon. C'est ici qu'elle apprend.
        /// </summary>
        protected abstract void Recompense(bool gagne);

        /// <summary>Le service est à rejouer (let) : le point ne compte pas.</summary>
        protected virtual void Rejouer() { }

        /// <summary>
        /// Ce qu'elle a appris, sous forme de texte (écrit par l'entraînement
        /// dans Assets/Resources/&lt;ressource&gt;.txt). null : rien à garder.
        /// Astuce : gardez la mémoire dans un champ <c>static</c> pour que les
        /// deux côtés de la table apprennent ensemble pendant l'entraînement.
        /// </summary>
        public virtual string Sauvegarder() { return null; }

        /// <summary>Recharge ce qu'elle a appris (texte écrit par <see cref="Sauvegarder"/>).</summary>
        public virtual void Charger(string texte) { }

        /// <summary>Taille de ce qu'elle a appris, en Ko (profilage).</summary>
        public virtual float TailleKo { get { return 0f; } }

        /// <summary>Taux d'exploration actuel (0 à 1), ou -1 s'il n'a pas de sens.</summary>
        public virtual float Exploration { get { return -1f; } }

        /// <summary>Une ligne sur son expérience, affichée pendant le match (touche Tab).</summary>
        public virtual string Experience { get { return ""; } }

        // ---------------------------------------------------------------------
        //  Fixé par l'environnement (ne pas modifier dans une IA)
        // ---------------------------------------------------------------------

        public ProfilIA profil;
        /// <summary>Côté de la table (0 gauche, 1 droite).</summary>
        public int cote;
        /// <summary>Faux pendant le tournoi : on mesure ce qu'elle sait, sans apprendre ni explorer.</summary>
        public bool apprendre = true;
        /// <summary>Imprécision du geste (écart type de la vitesse donnée, m/s), la même pour toutes.</summary>
        public float bruit = 0.15f;
        /// <summary>Où elle tient sa raquette au repos (distance au filet, hauteur).</summary>
        public float plan, hauteurRepos;

        /// <summary>Vitesse maximale de la raquette (m/s), comme un joueur humain.</summary>
        public const float VITESSE = 3.4f;
        /// <summary>Vitesse maximale qu'un coup peut donner à la balle (m/s).</summary>
        public const float VITESSE_COUP_MAX = 12f;

        // --- Mesures (profilage et tournoi), remplies par l'environnement ---
        public long decisions;
        public double msTotal, msMax;
        public int frappes, frappesLiftees;
        public double vitesseTotale;
        /// <summary>Hauteur de la balle à sa dernière frappe (case 0 à 3), -1 après un service.</summary>
        public int derniereHauteur = -1;
        public const int HAUTEURS = 4;
        public readonly int[] frappesParHauteur = new int[HAUTEURS];
        private static readonly float[] SEUILS_HAUTEUR = { 0.86f, 0.98f, 1.12f };

        // ---------------------------------------------------------------------
        //  Appelé par le jeu, l'entraînement et le tournoi
        // ---------------------------------------------------------------------

        public Vector3 Repos { get { return Monde(new Vector3(plan, hauteurRepos, 0f)); } }

        /// <summary>Elle regarde la balle et sa raquette (repère du monde) et dit où va sa raquette.</summary>
        public Vector3 Observer(Vector3 p, Vector3 v, Vector3 raquette)
        {
            long debut = System.Diagnostics.Stopwatch.GetTimestamp();
            Vector3 point = Monde(Placer(Local(p), Local(v), Local(raquette)));
            Compter(debut);
            return point;
        }

        /// <summary>La balle touche sa raquette : vitesse et effet de la balle renvoyée.</summary>
        public void Frapper(Vector3 p, Vector3 v, out Vector3 vSortie, out Vector3 wSortie)
        {
            long debut = System.Diagnostics.Stopwatch.GetTimestamp();
            Vector3 pL = Local(p);
            CoupIA c = ChoisirCoup(pL, Local(v));
            Agir(c, bruit, out vSortie, out wSortie);
            frappes++;
            vitesseTotale += vSortie.magnitude;
            if (c.lift > 0f) frappesLiftees++;
            derniereHauteur = Hauteur(pL.y);
            frappesParHauteur[derniereHauteur]++;
            Compter(debut);
        }

        /// <summary>Elle sert depuis <paramref name="p"/>.</summary>
        public void Servir(Vector3 p, out Vector3 vSortie, out Vector3 wSortie)
        {
            CoupIA c = ChoisirService(Local(p));
            Agir(c, bruit * 0.5f, out vSortie, out wSortie);
            derniereHauteur = -1;
        }

        /// <summary>Fin du point : la récompense de l'arbitre.</summary>
        public void FinPoint(bool gagne) { Recompense(gagne); }

        /// <summary>Le service est à rejouer.</summary>
        public void Annuler() { Rejouer(); }

        // ---------------------------------------------------------------------
        //  Outils
        // ---------------------------------------------------------------------

        private float S { get { return cote == 0 ? -1f : 1f; } }
        private Vector3 Local(Vector3 m) { return new Vector3(S * m.x, m.y, m.z); }
        private Vector3 Monde(Vector3 l) { return new Vector3(S * l.x, l.y, l.z); }

        /// <summary>Case de hauteur de la balle (pour les statistiques par situation).</summary>
        public static int Hauteur(float y)
        {
            int i = 0;
            while (i < SEUILS_HAUTEUR.Length && y >= SEUILS_HAUTEUR[i]) i++;
            return i;
        }

        /// <summary>Le geste : le coup voulu, limité et rendu imprécis, comme pour un joueur.</summary>
        private void Agir(CoupIA c, float sigma, out Vector3 v, out Vector3 w)
        {
            Vector3 vL = Vector3.ClampMagnitude(new Vector3(-c.avant, c.haut, c.cote), VITESSE_COUP_MAX);
            vL += new Vector3(Gauss(), Gauss(), Gauss()) * sigma;
            v = Monde(vL);
            Vector3 h = new Vector3(v.x, 0f, v.z);
            w = h.sqrMagnitude > 1e-4f ? Vector3.Cross(Vector3.up, h.normalized) * c.lift : Vector3.zero;
        }

        private void Compter(long debut)
        {
            double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - debut) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            decisions++;
            msTotal += ms;
            if (ms > msMax) msMax = ms;
        }

        public static float Gauss()
        {
            float u1 = Mathf.Max(Random.value, 1e-6f);
            float u2 = Random.value;
            return Mathf.Sqrt(-2f * Mathf.Log(u1)) * Mathf.Cos(2f * Mathf.PI * u2);
        }
    }
}
