using System.Collections.Generic;
using UnityEngine;

namespace PingPongIA
{
    /// <summary>
    /// La Brute : IA sans modèle (Q(λ)) spécialisée dans les points gagnés
    /// de façon agressive (smashes, frappes rapides, angles, lift) et les aces
    /// sur service.
    ///
    /// Reste 100 % model-free : n'utilise ni SimulateurBalle, ni ConfigJeu,
    /// ni GestionnaireMatch, et aucune action n'est interdite ou filtrée.
    /// </summary>
    public class IABrute : JoueurIA
    {
        // Mémoire partagée entre les deux côtés pendant l'entraînement.
        private static CerveauIA _cerveau = new CerveauIA();
        private static string _texteCharge;

        // Réglages Q(λ) adaptés au pas de 0,05 s (20 regards/s).
        private const float LAMBDA_BRUTE = 0.90f;
        private const float DECROISSANCE_EPISODES = 120000f;

        // Spécialisation Brute : uniquement via la récompense.
        private const float BONUS_PASSE = 0.20f;
        private const float BONUS_VICTOIRE_AGRESSIVE = 0.85f;
        private const float BONUS_ACE = 1.10f;

        private struct Decision
        {
            public int table;
            public int etat;
            public int action;
            public float r;
        }

        private readonly List<Decision> _fil = new List<Decision>(256);
        private bool _aServi;
        private int _frappesDansPoint;
        private CoupIA _dernierCoup;
        private float _bonusPasseDu;

        public override float TailleKo { get { return _cerveau.TailleKo; } }

        public override float Exploration
        {
            get
            {
                return Mathf.Max(CerveauIA.EPSILON_MIN, Mathf.Exp(-_cerveau.points / DECROISSANCE_EPISODES));
            }
        }

        public override string Experience
        {
            get
            {
                return _cerveau.points + " épisodes · exploration " + (Exploration * 100f).ToString("F0") +
                       " % · " + _cerveau.Placements + " déplacements appris";
            }
        }

        public override string Sauvegarder()
        {
            return _cerveau.EnTexte();
        }

        public override void Charger(string texte)
        {
            if (string.IsNullOrEmpty(texte) || texte == _texteCharge) return;
            CerveauIA charge = CerveauIA.DepuisTexte(texte);
            if (charge != null)
            {
                _cerveau = charge;
                _texteCharge = texte;
            }
        }

        private float Gamma
        {
            get { return Mathf.Pow(CerveauIA.GAMMA_SECONDE, profil != null ? profil.reaction : 0.05f); }
        }

        private int Decider(int table, int etat, float epsilon)
        {
            int a = _cerveau.Choisir(table, etat, apprendre, epsilon);
            if (apprendre)
            {
                if (_fil.Count > 2000) _fil.RemoveAt(0);
                _fil.Add(new Decision { table = table, etat = etat, action = a });
            }
            return a;
        }

        private void Recevoir(float r)
        {
            if (r == 0f || _fil.Count == 0) return;
            Decision d = _fil[_fil.Count - 1];
            d.r += r;
            _fil[_fil.Count - 1] = d;
        }

        /// <summary>
        /// Mesure purement liée à l'action choisie (sans information du jeu) :
        /// vitesse vers l'adversaire, smash vers le bas, effet lifté et angle latéral.
        /// </summary>
        private static float Agressivite(CoupIA c)
        {
            float puissance = Mathf.Clamp01(c.avant / VITESSE_COUP_MAX);
            float smash = c.haut < 0f ? 0.35f : 0f;
            float lift = c.lift > 0f ? 0.25f : 0f;
            float angle = Mathf.Abs(c.cote) > 0.5f ? 0.20f : 0f;
            return puissance * (1f + smash + lift + angle);
        }

        protected override Vector3 Placer(Vector3 balle, Vector3 vitesse, Vector3 raquette)
        {
            int a = Decider(CerveauIA.MOUVEMENT, CerveauIA.EtatMouvement(balle, vitesse), Exploration / 3f);
            return CerveauIA.DecoderMouvement(a, balle);
        }

        protected override CoupIA ChoisirCoup(Vector3 balle, Vector3 vitesse)
        {
            // Si la balle revient chez elle, son coup précédent a obligé l'adversaire à rejouer.
            if (_frappesDansPoint > 0) Recevoir(_bonusPasseDu);
            _bonusPasseDu = 0f;

            int a = Decider(CerveauIA.FRAPPE, CerveauIA.EtatFrappe(balle, vitesse), Exploration);
            CoupIA c = CerveauIA.DecoderCoup(a);
            _cerveau.coups++;
            _frappesDansPoint++;
            _dernierCoup = c;
            _bonusPasseDu = BONUS_PASSE * Agressivite(c);
            return c;
        }

        protected override CoupIA ChoisirService(Vector3 balle)
        {
            _fil.Clear();
            _aServi = true;
            _frappesDansPoint = 0;
            _bonusPasseDu = 0f;

            int a = Decider(CerveauIA.SERVICE, CerveauIA.EtatService(balle), Exploration);
            CoupIA c = CerveauIA.DecoderCoup(a);
            _cerveau.coups++;
            _dernierCoup = c;
            return c;
        }

        protected override void Recompense(bool gagne)
        {
            if (apprendre && _fil.Count > 0)
            {
                _cerveau.points++;
                float rFinale;
                if (gagne)
                {
                    float agr = Agressivite(_dernierCoup);
                    if (_aServi && _frappesDansPoint == 0)
                    {
                        // Ace ou service non retourné : gros bonus sur la séquence de service.
                        rFinale = 1f + BONUS_ACE + 0.4f * agr;
                    }
                    else if (_frappesDansPoint > 0)
                    {
                        // Point conclu sur une frappe : gros bonus si le coup gagnant était agressif.
                        rFinale = 1f + BONUS_VICTOIRE_AGRESSIVE * agr;
                    }
                    else
                    {
                        // Faute directe adverse au service sans frappe de l'IA.
                        rFinale = 1f;
                    }
                }
                else
                {
                    // Faute ou point perdu : pénalité brute sans aucun bonus.
                    rFinale = -1f;
                }

                Recevoir(rFinale);

                float g = Gamma;
                float l = LAMBDA_BRUTE;
                int n = _fil.Count;
                Decision d = _fil[n - 1];
                float G = d.r;
                _cerveau.Apprendre(d.table, d.etat, d.action, G);
                for (int k = n - 2; k >= 0; k--)
                {
                    Decision s = _fil[k + 1];
                    float v = _cerveau.ValeurMax(s.table, s.etat);
                    d = _fil[k];
                    G = d.r + g * ((1f - l) * v + l * G);
                    _cerveau.Apprendre(d.table, d.etat, d.action, G);
                }
            }
            ReinitialiserEpisode();
        }

        protected override void Rejouer()
        {
            ReinitialiserEpisode();
        }

        private void ReinitialiserEpisode()
        {
            _fil.Clear();
            _aServi = false;
            _frappesDansPoint = 0;
            _dernierCoup = default(CoupIA);
            _bonusPasseDu = 0f;
        }
    }
}
