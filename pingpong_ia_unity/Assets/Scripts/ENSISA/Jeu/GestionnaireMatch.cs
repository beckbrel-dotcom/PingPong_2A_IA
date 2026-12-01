using System.Collections.Generic;
using UnityEngine;

namespace PingPongIA
{
    public enum EtatMatch
    {
        AttenteService,
        EnCours,
        Point,
        FinDeManche,
        FinDePartie
    }

    /// <summary>
    /// L'arbitre. Il applique les règles du tennis de table :
    ///   - service : la balle rebondit dans le camp du serveur, puis dans le
    ///     camp adverse ; si elle touche le filet au passage, le service est
    ///     à rejouer (« let ») ;
    ///   - échange : la balle doit rebondir une seule fois dans le camp
    ///     adverse ; un rebond dans son propre camp, une balle dehors ou
    ///     dans le filet donnent le point à l'adversaire ; deux rebonds
    ///     donnent le point à celui qui a frappé ;
    ///   - on ne frappe pas la balle de volée : la toucher avant son rebond
    ///     dans son camp donne le point à l'adversaire ;
    ///   - deux services chacun, puis un seul à partir de l'égalité à un
    ///     point de la manche ; manche gagnée avec deux points d'écart ;
    ///   - le premier serveur est tiré au sort ; celui qui a servi en
    ///     premier une manche reçoit en premier la suivante ;
    ///   - service : la balle est lancée verticalement d'au moins 16 cm,
    ///     derrière la ligne de fond et au-dessus de la table, et frappée en
    ///     redescendant ;
    ///   - les joueurs changent de côté après chaque manche, et dans la
    ///     dernière manche possible dès que l'un d'eux atteint 5 points.
    /// </summary>
    public class GestionnaireMatch : MonoBehaviour
    {
        public PhysiqueBalle balle;
        public Raquette raquetteGauche;
        public Raquette raquetteDroite;

        public int scoreCible = 11;
        public int manchesPourGagner = 2;
        public string[] noms = { "GAUCHE", "DROITE" };

        public int pointsGauche { get; private set; }
        public int pointsDroite { get; private set; }
        public int manchesGauche { get; private set; }
        public int manchesDroite { get; private set; }
        public int numeroManche { get; private set; }
        public EtatMatch etat { get; private set; }
        public int serveur { get; private set; }
        /// <summary>Nombre de frappes dans l'échange en cours (service non compris).</summary>
        public int echanges { get; private set; }
        public int DernierFrappeur { get; private set; }
        public int vainqueur { get; private set; }

        // --- Statistiques du match (pour comparer les IA) -------------------
        public readonly int[] coupsGagnants = new int[2];
        public readonly int[] fautes = new int[2];
        public int pointsJoues { get; private set; }
        public int echangesCumules { get; private set; }
        public int echangeLePlusLong { get; private set; }
        public readonly List<string> scoresManches = new List<string>();

        /// <summary>Faux tant que la page d'accueil est ouverte.</summary>
        public bool partieCommencee;
        /// <summary>Vrai en match : les joueurs changent de côté (faux pendant la démonstration du menu).</summary>
        public bool changementsDeCote;

        /// <summary>Les joueurs doivent changer de côté (vrai : après la pause serviette de fin de manche).</summary>
        public System.Action<bool> SurChangementDeCote;
        /// <summary>Les joueurs sont arrivés de l'autre côté : tout ce qui dépend du côté doit être échangé.</summary>
        public System.Action SurEchangeCotes;
        /// <summary>Vrai quand les deux joueurs ont fini de marcher vers l'autre côté.</summary>
        public System.Func<bool> JoueursEnPlace;

        public System.Action<int, string> SurPoint;      // gagnant, raison
        public System.Action<string> SurAnnonce;
        public System.Action<EtatMatch> SurEtatChange;
        public System.Action<int> SurService;
        public System.Action<int> SurFinPartie;
        /// <summary>Fin d'une manche : numéro, gagnant, ses points, ceux du perdant.</summary>
        public System.Action<int, int, int, int> SurFinManche;

        private float _chrono;
        private float _delai = ConfigJeu.DELAI_ANNONCE;
        private float _chronoEchange;
        private int _phaseService;      // 1 : attend le rebond chez le serveur, 2 : chez le receveur
        private int _attenteFrappe = -1; // côté qui doit frapper, -1 si la balle n'a pas encore rebondi
        private bool _filetTouche;
        private int _premierServeur;
        private bool _changementPrevu;      // les joueurs traversent : on échange les côtés avant de reprendre
        private bool _changementFait;       // déjà fait à 5 points dans la manche décisive
        private float _lancer = -1f;        // lancer de service en cours (temps écoulé), < 0 sinon
        private float _hauteurFrappe;
        private Vector3 _pointLancer;

        /// <summary>Vitesse verticale du lancer de service : la balle monte d'environ 20 cm (règle : au moins 16 cm).</summary>
        private const float VITESSE_LANCER = 2.0f;

        private void Awake()
        {
            numeroManche = 1;
            vainqueur = -1;
            DernierFrappeur = -1;
            etat = EtatMatch.AttenteService;
        }

        /// <summary>Relie l'arbitre aux événements de la balle.</summary>
        public void Brancher()
        {
            balle.SurRebondTable += RebondTable;
            balle.SurSol += Sol;
            balle.SurFilet += (p) => { if (etat == EtatMatch.EnCours) _filetTouche = true; };
            balle.SurFrappe += Frappe;
        }

        private Raquette RaquetteDe(int cote)
        {
            return cote == 0 ? raquetteGauche : raquetteDroite;
        }

        public string Nom(int cote)
        {
            return noms[cote];
        }

        /// <summary>Un joueur n'a le droit de frapper qu'après le rebond dans son camp.</summary>
        public bool PeutFrapper(int cote)
        {
            return etat == EtatMatch.EnCours && _attenteFrappe == cote;
        }

        /// <summary>
        /// La raquette de ce côté peut-elle entrer en contact avec la balle ?
        /// Oui dès que la balle est en jeu et qu'il n'est pas celui qui vient
        /// de la frapper : c'est de la physique, pas une règle. Si le contact
        /// est interdit par les règles (volée), l'arbitre donne le point.
        /// </summary>
        public bool PeutToucher(int cote)
        {
            return etat == EtatMatch.EnCours && DernierFrappeur != cote;
        }

        private void Update()
        {
            _chrono += Time.deltaTime;

            switch (etat)
            {
                case EtatMatch.AttenteService:
                    if (_lancer >= 0f)
                    {
                        // Lancer de service : on frappe la balle quand elle redescend à hauteur de frappe.
                        _lancer += Time.deltaTime;
                        // (la frappe elle-même est déclenchée dans FixedUpdate, au pas de physique près)
                        if (_lancer > 1.2f) Servir();
                        break;
                    }
                    TenirBalle();
                    if (partieCommencee && _chrono >= (AttendLeJoueur ? 0.35f : ConfigJeu.DELAI_SERVICE) &&
                        !AttendLeSpeaker() && ServiceDemande()) LancerService();
                    break;

                case EtatMatch.EnCours:
                    _chronoEchange += Time.deltaTime;
                    Vector3 p = balle.Position;
                    if (_chronoEchange > 7f || Mathf.Abs(p.x) > 7f || Mathf.Abs(p.z) > 6f)
                    {
                        Sol(p);
                    }
                    break;

                case EtatMatch.Point:
                    if (_chrono >= _delai && CotesPrets()) PasserEtat(EtatMatch.AttenteService);
                    break;

                case EtatMatch.FinDeManche:
                    // On reprend quand la pause est finie ET que le speaker a fini d'annoncer
                    // (et, s'ils changent de côté, quand les joueurs sont arrivés).
                    if (_chrono >= _delai && !AttendLeSpeaker() && CotesPrets()) PasserEtat(EtatMatch.AttenteService);
                    break;
            }
        }

        /// <summary>
        /// Vrai tant que le speaker annonce quelque chose : on ne sert pas
        /// pendant qu'il parle, sinon sa voix commente un échange déjà parti.
        /// Au-delà de 12 s d'attente, on n'attend plus (sécurité).
        /// </summary>
        private bool AttendLeSpeaker()
        {
            return AnnonceurVocal.Occupe && _chrono < _delai + 12f;
        }

        /// <summary>
        /// Vrai si l'on peut reprendre le jeu. Quand les joueurs changent de
        /// côté, on attend qu'ils aient fini de marcher (15 s au plus), puis
        /// on échange tout ce qui dépend du côté.
        /// </summary>
        private bool CotesPrets()
        {
            if (!_changementPrevu) return true;
            if (JoueursEnPlace != null && !JoueursEnPlace() && _chrono < _delai + 15f) return false;
            _changementPrevu = false;
            EchangerCotes();
            if (SurEchangeCotes != null) SurEchangeCotes();
            return true;
        }

        /// <summary>
        /// Les joueurs ont changé de côté : chacun emporte son score, ses
        /// manches, ses statistiques et son tour de service.
        /// </summary>
        private void EchangerCotes()
        {
            int a = pointsGauche; pointsGauche = pointsDroite; pointsDroite = a;
            a = manchesGauche; manchesGauche = manchesDroite; manchesDroite = a;
            a = coupsGagnants[0]; coupsGagnants[0] = coupsGagnants[1]; coupsGagnants[1] = a;
            a = fautes[0]; fautes[0] = fautes[1]; fautes[1] = a;
            string n = noms[0]; noms[0] = noms[1]; noms[1] = n;
            for (int i = 0; i < scoresManches.Count; i++)
            {
                string[] parts = scoresManches[i].Split('-');
                if (parts.Length == 2) scoresManches[i] = parts[1] + "-" + parts[0];
            }
            serveur = 1 - serveur;
            _premierServeur = 1 - _premierServeur;
            DernierFrappeur = -1;
            Debug.Log("CHANGEMENT_COTE manche=" + numeroManche + " score=" + pointsGauche + "-" + pointsDroite +
                      " manches=" + manchesGauche + "-" + manchesDroite + " serveur=" + serveur);
            if (raquetteGauche != null) raquetteGauche.Replacer();
            if (raquetteDroite != null) raquetteDroite.Replacer();
        }

        /// <summary>Dernière manche possible du match (les deux joueurs à une manche de la victoire).</summary>
        private bool MancheDecisive
        {
            get { return manchesGauche == manchesPourGagner - 1 && manchesDroite == manchesPourGagner - 1; }
        }

        private void PasserEtat(EtatMatch e)
        {
            etat = e;
            _chrono = 0f;
            if (raquetteGauche != null) raquetteGauche.serviceDemande = false;
            if (raquetteDroite != null) raquetteDroite.serviceDemande = false;
            if (SurEtatChange != null) SurEtatChange(e);
        }

        /// <summary>Remet le match à zéro.</summary>
        public void Reinitialiser()
        {
            pointsGauche = 0;
            pointsDroite = 0;
            manchesGauche = 0;
            manchesDroite = 0;
            numeroManche = 1;
            echanges = 0;
            vainqueur = -1;
            _changementPrevu = false;
            _changementFait = false;
            _lancer = -1f;
            // Le premier serveur est tiré au sort, comme à l'arbitrage officiel.
            _premierServeur = Random.Range(0, 2);
            serveur = _premierServeur;
            DernierFrappeur = -1;
            pointsJoues = 0;
            echangesCumules = 0;
            echangeLePlusLong = 0;
            coupsGagnants[0] = coupsGagnants[1] = 0;
            fautes[0] = fautes[1] = 0;
            scoresManches.Clear();
            if (raquetteGauche != null) raquetteGauche.Replacer();
            if (raquetteDroite != null) raquetteDroite.Replacer();
            PasserEtat(EtatMatch.AttenteService);
        }

        private void TenirBalle()
        {
            Raquette r = RaquetteDe(serveur);
            if (r == null || balle == null) return;
            float s = ConfigJeu.Signe(serveur);
            balle.Tenir(r.transform.position + new Vector3(-s * 0.10f, 0.10f, 0f));
        }

        /// <summary>Vrai si le serveur est un joueur qui n'a pas encore lancé son service.</summary>
        public bool AttendLeJoueur
        {
            get
            {
                Raquette r = RaquetteDe(serveur);
                return etat == EtatMatch.AttenteService && partieCommencee && r != null && r.serviceManuel &&
                       _chrono >= 0.35f && _lancer < 0f;
            }
        }

        /// <summary>Une IA sert dès que le délai est passé ; un joueur sert quand il appuie.</summary>
        private bool ServiceDemande()
        {
            Raquette r = RaquetteDe(serveur);
            if (r == null || !r.serviceManuel) return true;
            if (!r.serviceDemande) return false;
            r.serviceDemande = false;
            return true;
        }

        /// <summary>
        /// Lancer de service : la balle, tenue derrière la ligne de fond et
        /// au-dessus de la table, est lancée verticalement sans effet ; elle
        /// sera frappée en redescendant (voir Update).
        /// </summary>
        private void LancerService()
        {
            Raquette r = RaquetteDe(serveur);
            if (r == null || r.Pilote == null) return;
            _hauteurFrappe = balle.Position.y;
            _pointLancer = balle.Position;
            balle.Lancer(balle.Position, new Vector3(0f, VITESSE_LANCER, 0f), Vector3.zero);
            _lancer = 0f;
        }

        /// <summary>
        /// La balle du lancer est frappée dès qu'elle redescend à hauteur de
        /// frappe. Le test est fait à chaque pas de physique : fait une fois
        /// par image, il ratait le moment quand le jeu ralentissait (la balle
        /// pouvait tomber jusqu'au sol entre deux images).
        /// </summary>
        private void FixedUpdate()
        {
            if (etat == EtatMatch.AttenteService && _lancer >= 0f && !balle.Tenue &&
                balle.Vitesse.y < 0f && balle.Position.y <= _hauteurFrappe)
            {
                Servir();
            }
        }

        private void Servir()
        {
            bool lancee = _lancer >= 0f;
            _lancer = -1f;
            Raquette r = RaquetteDe(serveur);
            if (r == null || r.Pilote == null) return;

            // Lancer vertical : la balle est frappée là où elle a été lancée.
            Vector3 depart = lancee ? _pointLancer : balle.Position;
            Vector3 v, w;
            r.Pilote.CalculerService(depart, out v, out w);
            balle.Lancer(depart, v, w);
            r.SignalerFrappe(v);

            DernierFrappeur = serveur;
            _phaseService = 1;
            _attenteFrappe = -1;
            _filetTouche = false;
            echanges = 0;
            _chronoEchange = 0f;
            PasserEtat(EtatMatch.EnCours);
            if (pointsJoues == 0) Debug.Log("PREMIER_SERVICE serveur=" + serveur + " nom=" + Nom(serveur));
            if (SurService != null) SurService(serveur);
        }

        // ------------------------------------------------------------------
        // Événements de la balle
        // ------------------------------------------------------------------

        private void RebondTable(Vector3 point, int cote)
        {
            if (etat != EtatMatch.EnCours) return;
            int receveur = 1 - DernierFrappeur;

            if (_phaseService == 1)
            {
                if (cote == serveur) _phaseService = 2;
                else MarquerPoint(receveur, "Faute de service", true);
                return;
            }

            if (_attenteFrappe < 0)
            {
                if (cote == receveur)
                {
                    if (_phaseService == 2 && _filetTouche)
                    {
                        Let();
                        return;
                    }
                    _attenteFrappe = receveur;
                    _phaseService = 0;
                }
                else
                {
                    MarquerPoint(receveur, _filetTouche ? "Dans le filet" : "Faute", true);
                }
                return;
            }

            // Deuxième rebond : le receveur n'a pas pu renvoyer la balle.
            MarquerPoint(DernierFrappeur, echanges == 0 ? "Ace !" : "Coup gagnant", false);
        }

        private void Sol(Vector3 point)
        {
            if (etat != EtatMatch.EnCours) return;

            if (_attenteFrappe >= 0)
            {
                MarquerPoint(DernierFrappeur, echanges == 0 ? "Ace !" : "Coup gagnant", false);
            }
            else
            {
                MarquerPoint(1 - DernierFrappeur, _filetTouche ? "Dans le filet" : "Balle dehors", true);
            }
        }

        private void Frappe(Vector3 point, Vector3 vitesse, int cote)
        {
            if (etat != EtatMatch.EnCours) return;
            bool volee = _attenteFrappe != cote;
            DernierFrappeur = cote;
            if (volee)
            {
                // Touchée avant d'avoir rebondi dans son camp : faute.
                MarquerPoint(1 - cote, "Volée", true);
                return;
            }
            _attenteFrappe = -1;
            _filetTouche = false;
            _phaseService = 0;
            _chronoEchange = 0f;
            echanges++;
        }

        private void Let()
        {
            if (SurAnnonce != null) SurAnnonce("Let — service à rejouer");
            _delai = 1.1f;
            PasserEtat(EtatMatch.Point);
        }

        private int CalculerServeur()
        {
            // Deux services chacun ; un seul à partir de l'égalité (10-10 en 11 points).
            int total = pointsGauche + pointsDroite;
            int seuil = 2 * (scoreCible - 1);
            int changements = total < seuil ? total / 2 : seuil / 2 + (total - seuil);
            return (_premierServeur + changements) % 2;
        }

        private void MarquerPoint(int gagnant, string raison, bool surFaute)
        {
            if (etat != EtatMatch.EnCours) return;

            if (gagnant == 0) pointsGauche++; else pointsDroite++;

            pointsJoues++;
            echangesCumules += echanges;
            if (echanges > echangeLePlusLong) echangeLePlusLong = echanges;
            if (surFaute) fautes[1 - gagnant]++; else coupsGagnants[gagnant]++;

            if (SurPoint != null) SurPoint(gagnant, raison);

            bool mancheGauche = pointsGauche >= scoreCible &&
                                pointsGauche - pointsDroite >= ConfigJeu.SCORE_ECART;
            bool mancheDroite = pointsDroite >= scoreCible &&
                                pointsDroite - pointsGauche >= ConfigJeu.SCORE_ECART;

            if (!mancheGauche && !mancheDroite)
            {
                serveur = CalculerServeur();
                _delai = ConfigJeu.DELAI_ANNONCE;
                // Dernière manche possible : on change de côté dès qu'un joueur atteint
                // la moitié des points (5 points en 11).
                if (changementsDeCote && !_changementFait && MancheDecisive &&
                    Mathf.Max(pointsGauche, pointsDroite) >= scoreCible / 2 && scoreCible >= 4)
                {
                    _changementFait = true;
                    _changementPrevu = true;
                    _delai = ConfigJeu.DELAI_ANNONCE + 0.6f;
                    if (SurAnnonce != null) SurAnnonce("Changement de côté");
                    if (SurChangementDeCote != null) SurChangementDeCote(false);
                }
                PasserEtat(EtatMatch.Point);
                return;
            }

            scoresManches.Add(pointsGauche + "-" + pointsDroite);
            if (mancheGauche) manchesGauche++; else manchesDroite++;
            if (SurFinManche != null)
            {
                SurFinManche(numeroManche, mancheGauche ? 0 : 1,
                             Mathf.Max(pointsGauche, pointsDroite), Mathf.Min(pointsGauche, pointsDroite));
            }

            if (manchesGauche >= manchesPourGagner || manchesDroite >= manchesPourGagner)
            {
                vainqueur = manchesGauche > manchesDroite ? 0 : 1;
                PasserEtat(EtatMatch.FinDePartie);
                if (SurAnnonce != null) SurAnnonce("Victoire : " + Nom(vainqueur));
                if (SurFinPartie != null) SurFinPartie(vainqueur);
                return;
            }

            if (SurAnnonce != null) SurAnnonce("Manche " + numeroManche + " : " + Nom(mancheGauche ? 0 : 1));
            pointsGauche = 0;
            pointsDroite = 0;
            numeroManche++;
            _changementFait = false;
            _premierServeur = 1 - _premierServeur;
            serveur = _premierServeur;
            _delai = Personnage.DUREE_PAUSE + 0.4f;   // les joueurs s'essuient, le speaker annonce le score
            PasserEtat(EtatMatch.FinDeManche);
            // Après la serviette, chacun va de l'autre côté de la table.
            if (changementsDeCote)
            {
                _changementPrevu = true;
                if (SurChangementDeCote != null) SurChangementDeCote(true);
            }
        }
    }
}
