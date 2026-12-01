using System.Collections.Generic;
using UnityEngine;

namespace PingPongIA
{
    /// <summary>Ce qui décide du coup joué quand une raquette touche la balle.</summary>
    public interface IPiloteRaquette
    {
        void CalculerFrappe(EtatBalle balle, out Vector3 v, out Vector3 w);
        void CalculerService(Vector3 depart, out Vector3 v, out Vector3 w);
    }

    /// <summary>
    /// La balle du jeu. Elle avance avec <see cref="SimulateurBalle"/> (la
    /// physique de l'environnement, cachée aux IA), détecte les
    /// frappes des raquettes et les chocs sur les obstacles, et prévient le
    /// reste du jeu par des événements.
    /// </summary>
    public class PhysiqueBalle : MonoBehaviour
    {
        public GestionnaireMatch arbitre;
        public Raquette[] raquettes = new Raquette[2];
        public List<ObstacleFlottant> obstacles = new List<ObstacleFlottant>();

        /// <summary>Vrai tant que la balle est tenue par le serveur.</summary>
        public bool Tenue { get; private set; }

        public EtatBalle Etat { get { return _etat; } }
        public Vector3 Position { get { return _etat.p; } }
        public Vector3 Vitesse { get { return Tenue ? Vector3.zero : _etat.v; } }
        public float NormeVitesse { get { return Vitesse.magnitude; } }

        public System.Action<Vector3, int> SurRebondTable;      // point, côté
        public System.Action<Vector3> SurFilet;
        public System.Action<Vector3> SurSol;
        public System.Action<Vector3, Vector3, int> SurFrappe;  // point, vitesse, côté
        public System.Action<Vector3> SurObstacle;
        /// <summary>La balle vient d'être déplacée d'un coup (service).</summary>
        public System.Action SurTeleportation;

        private EtatBalle _etat;
        private Vector3 _avant;
        private Transform _visuel;

        private void Awake()
        {
            _etat.p = new Vector3(0f, ConfigJeu.HAUTEUR_TABLE + 0.3f, 0f);
            _avant = _etat.p;
            Tenue = true;
            if (transform.childCount > 0) _visuel = transform.GetChild(0);
        }

        /// <summary>Tient la balle à un endroit donné (avant le service).</summary>
        public void Tenir(Vector3 position)
        {
            bool saut = (position - _etat.p).sqrMagnitude > 0.04f;
            Tenue = true;
            _etat.p = position;
            _etat.v = Vector3.zero;
            _etat.w = Vector3.zero;
            _avant = position;
            transform.position = position;
            if (saut && SurTeleportation != null) SurTeleportation();
        }

        /// <summary>Met la balle en jeu.</summary>
        public void Lancer(Vector3 position, Vector3 vitesse, Vector3 effet)
        {
            Tenue = false;
            _etat.p = position;
            _etat.v = vitesse;
            _etat.w = effet;
            _avant = position;
        }

        private void FixedUpdate()
        {
            if (Tenue) return;

            _avant = _etat.p;
            Vector3 contact;
            TypeContact type = SimulateurBalle.Pas(ref _etat, Time.fixedDeltaTime, out contact);

            switch (type)
            {
                case TypeContact.Table:
                    if (SurRebondTable != null) SurRebondTable(contact, ConfigJeu.CoteDe(contact.x));
                    break;
                case TypeContact.Filet:
                    if (SurFilet != null) SurFilet(contact);
                    break;
                case TypeContact.Sol:
                    if (SurSol != null) SurSol(contact);
                    break;
            }

            VerifierObstacles();
            VerifierRaquettes();
        }

        private void VerifierRaquettes()
        {
            if (arbitre == null) return;

            for (int i = 0; i < raquettes.Length; i++)
            {
                Raquette r = raquettes[i];
                if (r == null || r.Pilote == null) continue;
                // Raquette d'une IA : aucune règle ne la protège. Elle touche la
                // balle dès qu'elle est à portée (sauf juste après l'avoir
                // frappée) et l'arbitre juge ensuite (volée = faute).
                // Raquette d'un joueur : comme avant, contact seulement quand
                // c'est à lui de frapper.
                bool ia = r.Pilote is ControleurIA;
                if (!(ia ? arbitre.PeutToucher(r.cote) : arbitre.PeutFrapper(r.cote)) || !r.PretAFrapper) continue;

                // Distance entre la raquette et le trajet parcouru pendant ce pas.
                Vector3 centre = r.transform.position;
                Vector3 segment = _etat.p - _avant;
                float longueur2 = segment.sqrMagnitude;
                float f = longueur2 > 1e-8f
                    ? Mathf.Clamp01(Vector3.Dot(centre - _avant, segment) / longueur2)
                    : 0f;
                Vector3 proche = _avant + segment * f;
                if ((proche - centre).sqrMagnitude > r.portee * r.portee)
                {
                    continue;
                }

                _etat.p = proche;
                Vector3 v, w;
                r.Pilote.CalculerFrappe(_etat, out v, out w);
                _etat.v = v;
                _etat.w = Vector3.ClampMagnitude(w, ConfigJeu.EFFET_MAX);
                r.SignalerFrappe(v);

                if (SurFrappe != null) SurFrappe(proche, v, r.cote);
                return;
            }
        }

        /// <summary>
        /// Frappe « tolérante » du joueur humain aidé : il a appuyé un peu
        /// tard, mais la balle est encore tout près de sa raquette. On la
        /// renvoie depuis là où elle est. Renvoie vrai si la frappe a eu lieu.
        /// </summary>
        public bool FrappeTardive(Raquette r, float distanceMax)
        {
            if (Tenue || arbitre == null || r == null || r.Pilote == null) return false;
            if (!arbitre.PeutFrapper(r.cote)) return false;
            if ((_etat.p - r.transform.position).sqrMagnitude > distanceMax * distanceMax) return false;
            if (_etat.p.y < ConfigJeu.HAUTEUR_TABLE - 0.15f) return false;   // trop bas : la balle est perdue

            Vector3 v, w;
            r.Pilote.CalculerFrappe(_etat, out v, out w);
            _avant = _etat.p;
            _etat.v = v;
            _etat.w = Vector3.ClampMagnitude(w, ConfigJeu.EFFET_MAX);
            r.SignalerFrappe(v);
            if (SurFrappe != null) SurFrappe(_etat.p, v, r.cote);
            return true;
        }

        private void VerifierObstacles()
        {
            for (int i = 0; i < obstacles.Count; i++)
            {
                ObstacleFlottant o = obstacles[i];
                if (o == null || !o.isActiveAndEnabled) continue;

                Vector3 ecart = _etat.p - o.transform.position;
                float limite = o.rayon + ConfigJeu.RAYON_BALLE;
                if (ecart.sqrMagnitude > limite * limite) continue;

                Vector3 normale = ecart.sqrMagnitude > 1e-8f ? ecart.normalized : Vector3.up;
                float vn = Vector3.Dot(_etat.v, normale);
                if (vn >= 0f) continue;

                _etat.v = (_etat.v - 2f * vn * normale) * 0.85f;
                _etat.p = o.transform.position + normale * limite;
                o.Toucher();
                if (SurObstacle != null) SurObstacle(_etat.p);
            }
        }

        private void Update()
        {
            if (Tenue)
            {
                transform.position = _etat.p;
                return;
            }

            // Affichage lissé entre deux pas de physique.
            float f = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
            transform.position = Vector3.Lerp(_avant, _etat.p, f);

            if (_visuel != null && _etat.w.sqrMagnitude > 1f)
            {
                _visuel.Rotate(_etat.w.normalized, _etat.w.magnitude * Mathf.Rad2Deg * Time.deltaTime * 0.1f,
                               Space.World);
            }
        }
    }
}
