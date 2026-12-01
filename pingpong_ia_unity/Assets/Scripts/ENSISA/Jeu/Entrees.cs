using UnityEngine;

namespace PingPongIA
{
    /// <summary>
    /// Toutes les commandes du jeu, au clavier comme à la manette.
    ///
    /// Trois profils :
    ///   0 — un seul joueur : flèches ou ZQSD (WASD), Espace/Entrée pour
    ///       frapper, Maj pour smasher, et n'importe quelle manette ;
    ///   1 — joueur de gauche (deux joueurs) : ZQSD, Espace, Maj gauche, manette 1 ;
    ///   2 — joueur de droite (deux joueurs) : flèches, Entrée, Maj droite, manette 2.
    ///
    /// Manette (disposition Xbox) : stick gauche ou croix pour se déplacer,
    /// A ou X pour frapper et servir, B ou gâchette haute droite pour
    /// smasher, Start pour la pause.
    /// </summary>
    public static class Entrees
    {
        public const int SOLO = 0, JOUEUR_1 = 1, JOUEUR_2 = 2;

        private static bool _axesManette = true;

        private static float Axe(string nom)
        {
            if (!_axesManette) return 0f;
            try
            {
                return Input.GetAxisRaw(nom);
            }
            catch (System.ArgumentException)
            {
                // Axes absents des réglages du projet : la manette est ignorée.
                _axesManette = false;
                return 0f;
            }
        }

        private static float Zone(float v)
        {
            return Mathf.Abs(v) < 0.22f ? 0f : v;
        }

        /// <summary>Stick gauche et croix d'une manette (0 : toutes, 1 ou 2 : une seule).</summary>
        private static Vector2 Manette(int numero)
        {
            string p = "J" + numero;
            float x = Zone(Axe(p + "X")) + Zone(Axe(p + "DX"));
            float y = Zone(Axe(p + "Y")) + Zone(Axe(p + "DY"));
            return new Vector2(Mathf.Clamp(x, -1f, 1f), Mathf.Clamp(y, -1f, 1f));
        }

        private static float Touches(KeyCode moins, KeyCode plus, KeyCode moins2 = KeyCode.None,
                                     KeyCode plus2 = KeyCode.None)
        {
            float v = 0f;
            if (Input.GetKey(plus) || (plus2 != KeyCode.None && Input.GetKey(plus2))) v += 1f;
            if (Input.GetKey(moins) || (moins2 != KeyCode.None && Input.GetKey(moins2))) v -= 1f;
            return v;
        }

        /// <summary>Direction demandée : x vers la droite de l'écran, y vers le haut. Norme au plus 1.</summary>
        public static Vector2 Direction(int profil)
        {
            Vector2 d;
            switch (profil)
            {
                case JOUEUR_1:
                    // Z/Q (clavier français) ou W/A (clavier anglais).
                    d = new Vector2(Touches(KeyCode.Q, KeyCode.D, KeyCode.A), Touches(KeyCode.S, KeyCode.Z, KeyCode.None, KeyCode.W));
                    d += Manette(1);
                    break;
                case JOUEUR_2:
                    d = new Vector2(Touches(KeyCode.LeftArrow, KeyCode.RightArrow),
                                    Touches(KeyCode.DownArrow, KeyCode.UpArrow));
                    d += Manette(2);
                    break;
                default:
                    d = new Vector2(
                        Mathf.Clamp(Touches(KeyCode.LeftArrow, KeyCode.RightArrow) + Touches(KeyCode.Q, KeyCode.D, KeyCode.A), -1f, 1f),
                        Mathf.Clamp(Touches(KeyCode.DownArrow, KeyCode.UpArrow) + Touches(KeyCode.S, KeyCode.Z, KeyCode.None, KeyCode.W), -1f, 1f));
                    d += Manette(0);
                    break;
            }
            return Vector2.ClampMagnitude(d, 1f);
        }

        private static bool Bouton(int profil, int bouton)
        {
            switch (profil)
            {
                case JOUEUR_1: return Input.GetKeyDown(KeyCode.Joystick1Button0 + bouton);
                case JOUEUR_2: return Input.GetKeyDown(KeyCode.Joystick2Button0 + bouton);
                default: return Input.GetKeyDown(KeyCode.JoystickButton0 + bouton);
            }
        }

        /// <summary>Vrai à l'instant où le joueur appuie sur « frapper » (sert aussi à servir).</summary>
        public static bool Frappe(int profil)
        {
            if (Bouton(profil, 0) || Bouton(profil, 2)) return true;
            switch (profil)
            {
                case JOUEUR_1: return Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.F);
                case JOUEUR_2:
                    return Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) ||
                           Input.GetKeyDown(KeyCode.RightControl) || Input.GetKeyDown(KeyCode.Keypad0);
                default:
                    return Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) ||
                           Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetMouseButtonDown(0);
            }
        }

        /// <summary>Vrai à l'instant où le joueur appuie sur « smash ».</summary>
        public static bool Smash(int profil)
        {
            if (Bouton(profil, 1) || Bouton(profil, 5)) return true;
            switch (profil)
            {
                case JOUEUR_1: return Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.G);
                case JOUEUR_2: return Input.GetKeyDown(KeyCode.RightShift) || Input.GetKeyDown(KeyCode.KeypadPeriod);
                default:
                    return Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift) ||
                           Input.GetKeyDown(KeyCode.X) || Input.GetMouseButtonDown(1);
            }
        }

        /// <summary>Pause : Échap, P, ou Start sur une manette.</summary>
        public static bool Pause()
        {
            return Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P) ||
                   Input.GetKeyDown(KeyCode.JoystickButton7);
        }

        /// <summary>Retour en arrière dans les menus : Échap, Retour arrière, ou B sur une manette.</summary>
        public static bool Retour()
        {
            return Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Backspace) ||
                   Input.GetKeyDown(KeyCode.JoystickButton1);
        }

        /// <summary>N'importe quelle touche ou bouton (pour passer le générique).</summary>
        public static bool Quelconque()
        {
            return Input.anyKeyDown;
        }

        public static string TexteFrappe(int profil)
        {
            switch (profil)
            {
                case JOUEUR_1: return "Espace";
                case JOUEUR_2: return "Entrée";
                default: return "Espace";
            }
        }
    }
}
