using UnityEngine;

namespace PingPongIA
{
    /// <summary>
    /// La caméra du jeu : elle tourne autour de la table pendant le menu,
    /// propose quatre vues pendant le match (touche C), suit la balle en
    /// douceur et tremble sur les gros impacts.
    /// </summary>
    public class ControleurCamera : MonoBehaviour
    {
        public enum Vue
        {
            Diffusion,
            Dynamique,
            Joueur,
            Dessus
        }

        public PhysiqueBalle balle;
        public Vue vue = Vue.Diffusion;
        /// <summary>Vrai pendant le menu : la caméra tourne autour de la table.</summary>
        public bool modeMenu = true;
        /// <summary>Vrai sur l'écran de sélection : plan fixe sur les deux joueurs.</summary>
        public bool presentation;
        /// <summary>Côté du joueur humain, pour la vue « joueur ».</summary>
        public int coteJoueur;

        /// <summary>Option -grosplan 0|1 (joueur) ou 2|3 (main) : plans serrés, pour vérifier les modèles.</summary>
        public static int grosPlan = -1;

        private Raquette[] _raquettes;
        private Camera _camera;
        private int _coteFocus;
        private float _focus;

        /// <summary>Gros plan sur un joueur pendant son numéro (écran de sélection).</summary>
        public void Focaliser(int cote, float duree)
        {
            _coteFocus = cote;
            _focus = duree;
        }

        private int _coteFete;
        private float _fete;

        /// <summary>Plan sur le vainqueur pendant son show de victoire.</summary>
        public void Celebrer(int cote, float duree)
        {
            _coteFete = cote;
            _fete = duree;
        }

        private float _angle = 25f;
        private float _tremblement;
        private float _zoom;
        private Vector3 _position;
        private Quaternion _rotation;
        private float _champ = 50f;
        private bool _initialise;

        public static string NomVue(Vue v)
        {
            switch (v)
            {
                case Vue.Diffusion: return "Vue diffusion";
                case Vue.Dynamique: return "Vue dynamique";
                case Vue.Joueur: return "Vue joueur";
                default: return "Vue de dessus";
            }
        }

        private void Awake()
        {
            _camera = GetComponent<Camera>();
        }

        public Vue VueSuivante()
        {
            vue = (Vue)(((int)vue + 1) % 4);
            return vue;
        }

        /// <summary>Fait trembler la caméra (force en mètres).</summary>
        public void Secouer(float force)
        {
            _tremblement = Mathf.Max(_tremblement, force);
        }

        /// <summary>Petit coup de zoom, pour souligner un smash.</summary>
        public void Zoomer(float force)
        {
            _zoom = Mathf.Max(_zoom, force);
        }

        private void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            Vector3 b = balle != null ? balle.transform.position : new Vector3(0f, 0.9f, 0f);
            b.x = Mathf.Clamp(b.x, -2.2f, 2.2f);

            Vector3 position;
            Vector3 regard;
            float champ;

            if (modeMenu && presentation)
            {
                position = new Vector3(0f, 1.30f, -4.5f);
                regard = new Vector3(0f, 0.40f, 0f);
                champ = 44f;
                if (_focus > 0f)
                {
                    _focus -= dt;
                    float s = ConfigJeu.Signe(_coteFocus);
                    position = new Vector3(s * 1.35f, 1.30f, -3.3f);
                    regard = new Vector3(s * 1.75f, 0.62f, 0f);
                }
            }
            else if (modeMenu)
            {
                _angle += dt * 7f;
                float a = _angle * Mathf.Deg2Rad;
                position = new Vector3(-Mathf.Sin(a) * 3.9f, 1.75f + Mathf.Sin(a * 0.7f) * 0.25f,
                                       -Mathf.Abs(Mathf.Cos(a)) * 3.2f - 1.1f);
                regard = new Vector3(-0.6f, 0.85f, 0f);
                champ = 48f;
            }
            else
            {
                switch (vue)
                {
                    case Vue.Dynamique:
                        // Suit la balle de côté, en légère plongée : toute la table
                        // et les deux joueurs restent dans l'image (avant, la caméra
                        // était à hauteur de table et coupait la moitié du jeu).
                        position = new Vector3(b.x * 0.35f, 2.45f, -3.9f);
                        regard = new Vector3(b.x * 0.45f, 0.72f, 0.25f);
                        champ = 52f;
                        break;
                    case Vue.Joueur:
                        float s = ConfigJeu.Signe(coteJoueur);
                        // Plus haut, plus loin et décalée du côté de la raquette : le
                        // corps du joueur ne cache plus l'endroit où arrive la balle.
                        // La caméra suit la raquette, décalée de son côté : la ligne de
                        // vue vers la balle passe à côté du corps au lieu de le traverser.
                        float zr = RaquetteJoueurZ();
                        position = new Vector3(s * 4.5f, 2.9f, zr + s * 0.85f);
                        regard = new Vector3(-s * 0.4f, 0.70f, zr * 0.5f + s * 0.25f);
                        champ = 52f;
                        break;
                    case Vue.Dessus:
                        // Forte plongée sous la rampe d'éclairage (à 4,3 m). Avant, la
                        // caméra était à 4,4 m, au-dessus de la rampe : écran noir.
                        position = new Vector3(b.x * 0.08f, 3.9f, -2.2f);
                        regard = new Vector3(b.x * 0.10f, 0.60f, 0.25f);
                        champ = 60f;
                        break;
                    default:
                        // Plan « télévision » : plus haut qu'avant pour voir la
                        // profondeur de la table et la trajectoire de la balle.
                        position = new Vector3(b.x * 0.10f, 2.85f, -4.9f);
                        regard = new Vector3(b.x * 0.14f, 0.70f, 0.3f);
                        champ = 46f;
                        break;
                }
            }

            if (_fete > 0f && !modeMenu)
            {
                _fete -= dt;
                float sf = ConfigJeu.Signe(_coteFete);
                float tour = Mathf.Sin(_fete * 0.6f) * 0.7f;
                position = new Vector3(sf * (0.9f + tour * 0.4f), 1.5f, -3.4f);
                regard = new Vector3(sf * 2.0f, 1.25f, 0f);
                champ = 46f;
            }

            if (grosPlan >= 0 && !modeMenu)
            {
                // 0, 1 : plan sur le joueur ; 2, 3 : plan très serré sur sa main.
                float sg = ConfigJeu.Signe(grosPlan % 2);
                position = new Vector3(sg * 0.55f, 1.45f, -sg * 0.4f - 2.6f);
                regard = new Vector3(sg * 1.95f, 0.95f, -sg * 0.2f);
                champ = 40f;
                if (grosPlan >= 2)
                {
                    if (_raquettes == null) _raquettes = FindObjectsOfType<Raquette>();
                    foreach (Raquette r in _raquettes)
                    {
                        if (r.cote != grosPlan % 2 || r.Visuel == null) continue;
                        regard = r.Visuel.position + Vector3.down * 0.08f;
                        position = regard + new Vector3(-sg * 0.35f, 0.18f, -0.55f);
                        champ = 32f;
                    }
                }
            }

            Quaternion rotation = Quaternion.LookRotation(regard - position, Vector3.up);

            if (!_initialise)
            {
                _position = position;
                _rotation = rotation;
                _champ = champ;
                _initialise = true;
            }

            float k = 1f - Mathf.Exp(-dt * (modeMenu ? 2f : 3.5f));
            _position = Vector3.Lerp(_position, position, k);
            _rotation = Quaternion.Slerp(_rotation, rotation, k);
            _champ = Mathf.Lerp(_champ, champ, k);

            _tremblement = Mathf.MoveTowards(_tremblement, 0f, dt * 0.25f);
            _zoom = Mathf.MoveTowards(_zoom, 0f, dt * 2.5f);

            transform.position = _position + Random.insideUnitSphere * _tremblement;
            transform.rotation = _rotation;
            if (_camera != null) _camera.fieldOfView = _champ - _zoom * 6f;
        }

        private Raquette _raquetteJoueur;

        /// <summary>Position latérale (z) de la raquette du joueur, lissée.</summary>
        private float RaquetteJoueurZ()
        {
            if (_raquetteJoueur == null || _raquetteJoueur.cote != coteJoueur)
            {
                _raquetteJoueur = null;
                foreach (Raquette r in FindObjectsOfType<Raquette>())
                {
                    if (r.cote == coteJoueur) _raquetteJoueur = r;
                }
            }
            float z = _raquetteJoueur != null ? _raquetteJoueur.transform.position.z : 0f;
            _zRaquette = Mathf.Lerp(_zRaquette, z, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 4f));
            return _zRaquette;
        }

        private float _zRaquette;
    }
}
