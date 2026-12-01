using UnityEngine;


namespace PingPongIA
{
    /// <summary>
    /// Branche une IA (n'importe quelle JoueurIA : l'IA Libre ou une IA
    /// ajoutée, voir JoueurIA.cs) sur une raquette du jeu :
    ///   - il lui montre la balle à intervalles réguliers (son temps de
    ///     réaction) et envoie la raquette là où elle le décide ;
    ///   - au moment du contact, il lui demande le coup à jouer ;
    ///   - à la fin du point, il lui transmet la récompense de l'arbitre.
    /// L'IA ne reçoit que des observations (position et vitesse de la balle) :
    /// elle n'a accès ni au simulateur, ni aux règles, ni aux dimensions.
    /// Le temps passé à décider est mesuré : c'est une donnée du projet.
    /// </summary>
    public class ControleurIA : MonoBehaviour, IPiloteRaquette
    {
        public const string NOM = "Libre";
        public const string DESCRIPTION =
            "IA sans modèle : elle ne connaît ni la physique, ni les règles, ni la table. Elle voit la balle, " +
            "agit, et apprend de ses points gagnés et perdus (Q(λ) pour se placer, frapper et servir).";

        private int _profil;
        /// <summary>Laquelle des IA Libres pilote cette raquette (voir ProfilsIA).</summary>
        public int Profil
        {
            get { return _profil; }
            set
            {
                if (value == _profil && _agent != null) return;
                _profil = value;
                _agent = null;          // le prochain regard crée le joueur de ce profil
                ReinitialiserMesures();
            }
        }

        public Raquette raquette;
        public Raquette adversaire;
        public PhysiqueBalle balle;
        public GestionnaireMatch arbitre;

        public float DernierTempsMs { get; private set; }
        public float TempsDecisionMoyen { get; private set; }
        public float TempsDecisionMax { get; private set; }
        public int NombreDecisions { get; private set; }
        public int CoupsJoues { get; private set; }
        public string NomStrategie { get { return ProfilsIA.Profil(_profil).nom; } }
        public ProfilIA ProfilActif { get { return _agent != null ? _agent.profil : ProfilsIA.Profil(_profil); } }
        /// <summary>Le joueur IA qui tient cette raquette.</summary>
        public JoueurIA Joueur { get { return Agent; } }
        /// <summary>Le cerveau de l'IA Libre, ou null pour une IA ajoutée.</summary>
        public CerveauIA Cerveau { get { return CerveauIA.De(Agent); } }

        private JoueurIA _agent;
        private float _chrono;
        private Vector3 _cible;
        private readonly System.Diagnostics.Stopwatch _montre = new System.Diagnostics.Stopwatch();

        private JoueurIA Agent
        {
            get
            {
                if (_agent == null && raquette != null)
                {
                    // Son « corps » : l'endroit où il tient sa raquette au repos.
                    Vector3 repos = raquette.PositionRepos;
                    _agent = ProfilsIA.CreerJoueur(_profil, raquette.cote, Mathf.Abs(repos.x), repos.y);
                    // En match, elle joue ce qu'elle a appris à l'entraînement : ni
                    // exploration au hasard, ni changement de son cerveau (comme au tournoi).
                    _agent.apprendre = false;
                }
                return _agent;
            }
        }

        private void Start()
        {
            if (raquette != null) _cible = raquette.PositionRepos;
        }

        /// <summary>
        /// Changement de côté : ce sont les joueurs qui changent de côté, pas
        /// les raquettes. Les deux contrôleurs échangent donc leur joueur (son
        /// coup en attente de récompense) et leurs mesures.
        /// </summary>
        public static void Echanger(ControleurIA a, ControleurIA b)
        {
            if (a == null || b == null) return;
            JoueurIA g = a.Agent; a._agent = b.Agent; b._agent = g;
            int pr = a._profil; a._profil = b._profil; b._profil = pr;
            float f;
            f = a.DernierTempsMs; a.DernierTempsMs = b.DernierTempsMs; b.DernierTempsMs = f;
            f = a.TempsDecisionMoyen; a.TempsDecisionMoyen = b.TempsDecisionMoyen; b.TempsDecisionMoyen = f;
            f = a.TempsDecisionMax; a.TempsDecisionMax = b.TempsDecisionMax; b.TempsDecisionMax = f;
            int n;
            n = a.NombreDecisions; a.NombreDecisions = b.NombreDecisions; b.NombreDecisions = n;
            n = a.CoupsJoues; a.CoupsJoues = b.CoupsJoues; b.CoupsJoues = n;
            foreach (ControleurIA ia in new[] { a, b })
            {
                if (ia.raquette == null) continue;
                if (ia._agent != null) ia._agent.cote = ia.raquette.cote;
                ia._cible = ia.raquette.PositionRepos;
            }
        }

        public void ReinitialiserMesures()
        {
            NombreDecisions = 0;
            TempsDecisionMoyen = 0f;
            TempsDecisionMax = 0f;
            DernierTempsMs = 0f;
            CoupsJoues = 0;
        }

        // Au pas fixe de la physique, comme à l'entraînement : l'IA regarde la
        // balle toutes les 0,1 s de jeu, quel que soit le nombre d'images par seconde.
        private void FixedUpdate()
        {
            if (raquette == null || balle == null || arbitre == null || Agent == null) return;

            raquette.vitesseMax = JoueurIA.VITESSE;
            _agent.bruit = Bruit();

            _chrono += Time.fixedDeltaTime;
            if (_chrono >= _agent.profil.reaction - 1e-5f)
            {
                _chrono = 0f;
                Observer();
            }
            raquette.Cible = _cible;
        }

        /// <summary>Regarde la balle et décide où placer la raquette.</summary>
        private void Observer()
        {
            // Entre deux points, chacun retourne à sa place : c'est la remise en
            // jeu (le début d'un nouvel épisode), faite par l'environnement.
            // Pendant l'échange, l'IA décide seule : on ne lui dit pas à qui
            // c'est le tour.
            bool balleEnJeu = arbitre.etat == EtatMatch.EnCours && !balle.Tenue;
            if (!balleEnJeu)
            {
                _cible = _agent.Repos;
                return;
            }
            _montre.Restart();
            _cible = _agent.Observer(balle.Position, balle.Vitesse, raquette.transform.position);
            _montre.Stop();
            Mesurer((float)_montre.Elapsed.TotalMilliseconds);
        }

        private void Mesurer(float ms)
        {
            DernierTempsMs = ms;
            NombreDecisions++;
            TempsDecisionMoyen += (ms - TempsDecisionMoyen) / NombreDecisions;
            if (ms > TempsDecisionMax) TempsDecisionMax = ms;
        }

        public void CalculerFrappe(EtatBalle etat, out Vector3 v, out Vector3 w)
        {
            _montre.Restart();
            Agent.Frapper(etat.p, etat.v, out v, out w);
            _montre.Stop();
            Mesurer((float)_montre.Elapsed.TotalMilliseconds);
            CoupsJoues++;
        }

        public void CalculerService(Vector3 depart, out Vector3 v, out Vector3 w)
        {
            Agent.Servir(depart, out v, out w);
        }

        /// <summary>
        /// Imprécision du geste : la même en toutes circonstances. L'IA joue
        /// pareil quelle que soit la difficulté choisie par le joueur (la
        /// difficulté ne règle que l'aide au joueur humain).
        /// </summary>
        private float Bruit()
        {
            return 0.15f;
        }

        /// <summary>Appelé à la fin de chaque point : la récompense de l'arbitre.</summary>
        public void NotifierFinPoint(bool gagne)
        {
            if (Agent == null || arbitre == null) return;
            _agent.FinPoint(gagne);   // seulement la récompense : gagné ou perdu
        }

        /// <summary>Le service est à rejouer (let).</summary>
        public void AnnulerCoup()
        {
            if (Agent != null) _agent.Annuler();
        }

    }
}
