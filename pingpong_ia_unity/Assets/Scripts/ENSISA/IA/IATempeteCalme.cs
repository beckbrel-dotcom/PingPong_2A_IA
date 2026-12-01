using System.Collections.Generic;
using UnityEngine;

namespace PingPongIA
{
    /// <summary>
    /// Tempête calme : IA sans modèle (Q(λ)) qui conserve les services incisifs
    /// (bonus sur ace / service gagnant direct) tout en privilégiant la régularité
    /// en échange (aucun bonus sur frappe intermédiaire, bonus modéré en conclusion)
    /// pour éviter les sorties de balle excessives sur smash.
    ///
    /// Reste 100 % model-free : n'utilise ni SimulateurBalle, ni ConfigJeu,
    /// ni GestionnaireMatch, et aucune action n'est interdite ou filtrée.
    /// </summary>
    public class IATempeteCalme : JoueurIA
    {
        // Mémoire partagée entre les deux côtés pendant l'entraînement.
        private static CerveauIA _cerveau = new CerveauIA();
        private static string _texteCharge;

        // Q(λ) aligné sur CerveauIA pour garder des déplacements propres (peu de volées).
        private const float LAMBDA_CALME = CerveauIA.LAMBDA;
        private const float DECROISSANCE_EPISODES = 120000f;

        // Phase 1 (0..500k épisodes ≈ 250k pts) : apprentissage pur +1 / -1 pour bâtir des
        // échanges propres (~85 % dans la table, peu de volées) sans verrouiller l'auto-jeu.
        // Phase 2 (>= 500k épisodes, dont toute la ligue) : activation du bonus d'ace sur
        // le service (_fil[0]) + léger bonus de finition propre en échange.
        private const long SEUIL_SPECIALISATION = 500000L;
        private const float BONUS_ACE = 0.70f;
        private const float BONUS_FINITION = 0.15f;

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

        private static float Agressivite(CoupIA c)
        {
            float puissance = Mathf.Clamp01(c.avant / VITESSE_COUP_MAX);
            float smash = c.haut < 0f ? 0.30f : 0f;
            float lift = c.lift > 0f ? 0.20f : 0f;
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
            int a = Decider(CerveauIA.FRAPPE, CerveauIA.EtatFrappe(balle, vitesse), Exploration);
            CoupIA c = CerveauIA.DecoderCoup(a);
            _cerveau.coups++;
            _frappesDansPoint++;
            _dernierCoup = c;
            return c;
        }

        protected override CoupIA ChoisirService(Vector3 balle)
        {
            _fil.Clear();
            _aServi = true;
            _frappesDansPoint = 0;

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
                    bool specialise = _cerveau.points >= SEUIL_SPECIALISATION;
                    float agr = specialise ? Agressivite(_dernierCoup) : 0f;
                    if (specialise && _aServi && _frappesDansPoint == 0)
                    {
                        // Le bonus d'ace est appliqué directement à _fil[0] (le service) :
                        // les décisions de déplacement restent sur une récompense pure +1 / -1.
                        Decision d0 = _fil[0];
                        d0.r += BONUS_ACE + 0.25f * agr;
                        _fil[0] = d0;
                        rFinale = 1f;
                    }
                    else if (specialise && _frappesDansPoint > 0)
                    {
                        rFinale = 1f + BONUS_FINITION * agr;
                    }
                    else
                    {
                        rFinale = 1f;
                    }
                }
                else
                {
                    rFinale = -1f;
                }

                Recevoir(rFinale);

                float g = Gamma;
                float l = LAMBDA_CALME;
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
        }
    }
}
