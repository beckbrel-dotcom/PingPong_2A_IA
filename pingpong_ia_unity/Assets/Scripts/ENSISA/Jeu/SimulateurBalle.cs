using UnityEngine;

namespace PingPongIA
{
    public enum TypeContact
    {
        Aucun,
        Table,
        Filet,
        Sol
    }

    /// <summary>Position, vitesse et effet (vitesse de rotation) de la balle.</summary>
    public struct EtatBalle
    {
        public Vector3 p;
        public Vector3 v;
        public Vector3 w;
    }

    /// <summary>Résultat du calcul d'un tir vers un point de la table.</summary>
    public struct ResultatTir
    {
        public bool valide;
        public Vector3 v;
        public Vector3 w;
        public Vector3 impact;
        public float tempsVol;
        public float margeFilet;
    }

    /// <summary>
    /// Le modèle physique de la balle, sans aucun objet Unity : gravité,
    /// frottement de l'air, force de Magnus, rebonds sur la table, le filet
    /// et le sol.
    ///
    /// C'est l'environnement : il fait avancer la balle (dans le jeu et à
    /// l'entraînement) et sert à l'aide du joueur humain (où aller, viser).
    /// Les IA, elles, n'y ont jamais accès : elles sont sans modèle.
    /// </summary>
    public static class SimulateurBalle
    {
        /// <summary>Pas de temps de la physique (120 pas par seconde).</summary>
        public const float DT = 1f / 120f;

        public static Vector3 Acceleration(Vector3 v, Vector3 w)
        {
            Vector3 a = new Vector3(0f, ConfigJeu.GRAVITE, 0f);
            a -= ConfigJeu.COEFFICIENT_TRAINEE * v.magnitude * v;
            a += ConfigJeu.COEFFICIENT_MAGNUS * Vector3.Cross(w, v);
            return a;
        }

        /// <summary>Vol libre, sans collision (utilisé pour viser).</summary>
        private static void Avancer(ref EtatBalle e, float dt)
        {
            e.v += Acceleration(e.v, e.w) * dt;
            e.p += e.v * dt;
            e.w *= 1f - ConfigJeu.AMORTISSEMENT_EFFET * dt;
        }

        /// <summary>
        /// Avance la balle d'un pas de temps et traite les collisions.
        /// Renvoie ce que la balle a touché pendant ce pas.
        /// </summary>
        public static TypeContact Pas(ref EtatBalle e, float dt, out Vector3 contact)
        {
            Vector3 p0 = e.p;
            Avancer(ref e, dt);

            float r = ConfigJeu.RAYON_BALLE;
            contact = e.p;

            // --- Filet : la balle traverse le plan x = 0 ---------------------
            if (p0.x * e.p.x < 0f)
            {
                float t = p0.x / (p0.x - e.p.x);
                float y = Mathf.Lerp(p0.y, e.p.y, t);
                float z = Mathf.Lerp(p0.z, e.p.z, t);
                float haut = ConfigJeu.HAUTEUR_TABLE + ConfigJeu.HAUTEUR_FILET;

                if (y < haut + r * 0.5f && y > ConfigJeu.HAUTEUR_TABLE - 0.02f &&
                    Mathf.Abs(z) <= ConfigJeu.DEMI_LARGEUR + ConfigJeu.DEBORD_FILET)
                {
                    contact = new Vector3(0f, y, z);
                    if (y > haut - r)
                    {
                        // La balle touche la bande : elle passe, mais ralentie.
                        e.v.x *= 0.55f;
                        e.v.z *= 0.8f;
                        e.v.y = Mathf.Abs(e.v.y) * 0.3f + 0.6f;
                        e.p.y = Mathf.Max(e.p.y, haut + r);
                    }
                    else
                    {
                        // La balle reste de son côté et retombe.
                        float cote = p0.x < 0f ? -1f : 1f;
                        e.p.x = cote * (r + 0.005f);
                        e.v.x = -e.v.x * 0.12f;
                        e.v.y *= 0.4f;
                        e.v.z *= 0.4f;
                    }
                    e.w *= 0.3f;
                    return TypeContact.Filet;
                }
            }

            // --- Plateau de la table -----------------------------------------
            float yTable = ConfigJeu.HAUTEUR_TABLE + r;
            if (e.v.y < 0f && p0.y >= yTable && e.p.y < yTable &&
                Mathf.Abs(e.p.x) <= ConfigJeu.DEMI_LONGUEUR + r &&
                Mathf.Abs(e.p.z) <= ConfigJeu.DEMI_LARGEUR + r)
            {
                e.p.y = yTable + (yTable - e.p.y) * ConfigJeu.RESTITUTION_TABLE;
                e.v.y = -e.v.y * ConfigJeu.RESTITUTION_TABLE;
                e.v.x *= 1f - ConfigJeu.FROTTEMENT_TABLE;
                e.v.z *= 1f - ConfigJeu.FROTTEMENT_TABLE;

                // L'effet « mord » sur la table : une balle liftée accélère.
                Vector3 pousse = Vector3.Cross(e.w, Vector3.up) * ConfigJeu.EFFET_AU_REBOND;
                e.v.x += pousse.x;
                e.v.z += pousse.z;
                e.w *= 0.6f;

                contact = new Vector3(e.p.x, ConfigJeu.HAUTEUR_TABLE, e.p.z);
                return TypeContact.Table;
            }

            // --- Sol ------------------------------------------------------------
            if (e.p.y < r && e.v.y < 0f)
            {
                e.p.y = r;
                e.v.y = -e.v.y * 0.55f;
                e.v.x *= 0.75f;
                e.v.z *= 0.75f;
                contact = new Vector3(e.p.x, 0f, e.p.z);
                return TypeContact.Sol;
            }

            return TypeContact.Aucun;
        }

        /// <summary>
        /// Prévoit où un joueur peut frapper la balle : après son rebond
        /// dans son camp, de préférence au niveau de <paramref name="xPrefere"/>
        /// (distance au filet), sinon au sommet du rebond.
        /// </summary>
        public static bool PredireInterception(EtatBalle e, int cote, float xPrefere,
                                               out Vector3 point, out float temps)
        {
            float s = ConfigJeu.Signe(cote);
            int rebonds = 0;
            float t = 0f;
            bool trouve = false;
            float meilleurY = float.NegativeInfinity;
            point = e.p;
            temps = 0f;

            for (int i = 0; i < 360; i++)
            {
                Vector3 c;
                TypeContact contact = Pas(ref e, DT, out c);
                t += DT;

                if (contact == TypeContact.Sol) break;
                if (contact == TypeContact.Table)
                {
                    if (c.x * s > 0f)
                    {
                        rebonds++;
                        if (rebonds >= 2) break;
                    }
                    else if (rebonds > 0)
                    {
                        break;
                    }
                }

                if (rebonds == 1)
                {
                    if (e.p.y < ConfigJeu.HAUTEUR_TABLE - 0.10f) break;
                    if (e.p.x * s >= xPrefere)
                    {
                        point = e.p;
                        temps = t;
                        return true;
                    }
                    if (e.p.y > meilleurY)
                    {
                        meilleurY = e.p.y;
                        point = e.p;
                        temps = t;
                        trouve = true;
                    }
                }
            }
            return trouve;
        }

        /// <summary>
        /// Calcule la vitesse à donner à la balle pour qu'elle retombe sur
        /// <paramref name="cible"/>. La première estimation est balistique
        /// (gravité seule) ; elle est ensuite corrigée en simulant le vol
        /// réel (air et effet), par approximations successives.
        /// </summary>
        public static ResultatTir ResoudreTir(Vector3 depart, Vector3 cible, float vitesse,
                                              float lift, float effetCote, float dt, int iterations = 4)
        {
            ResultatTir res = new ResultatTir();
            cible.y = ConfigJeu.HAUTEUR_TABLE + ConfigJeu.RAYON_BALLE;
            Vector3 visee = cible;
            float hautFilet = ConfigJeu.HAUTEUR_TABLE + ConfigJeu.HAUTEUR_FILET + ConfigJeu.RAYON_BALLE;
            bool traverse = false;

            for (int iteration = 0; iteration < iterations; iteration++)
            {
                Vector3 d = visee - depart;
                d.y = 0f;
                float distance = d.magnitude;
                if (distance < 0.05f) return res;

                Vector3 direction = d / distance;
                float duree = distance / vitesse;
                float vy = (cible.y - depart.y - 0.5f * ConfigJeu.GRAVITE * duree * duree) / duree;

                EtatBalle e = new EtatBalle();
                e.p = depart;
                e.v = direction * vitesse + Vector3.up * vy;
                e.w = Vector3.Cross(Vector3.up, direction) * lift + Vector3.up * effetCote;

                res.v = e.v;
                res.w = e.w;
                res.margeFilet = 1f;
                traverse = false;

                bool tombe = false;
                float t = 0f;
                int pasMax = Mathf.CeilToInt(2.5f / dt);
                for (int k = 0; k < pasMax; k++)
                {
                    Vector3 avant = e.p;
                    Avancer(ref e, dt);
                    t += dt;

                    if (!traverse && avant.x * e.p.x <= 0f && avant.x != e.p.x)
                    {
                        float f = avant.x / (avant.x - e.p.x);
                        res.margeFilet = Mathf.Lerp(avant.y, e.p.y, f) - hautFilet;
                        traverse = true;
                    }

                    if (e.v.y < 0f && e.p.y <= cible.y)
                    {
                        float f = (avant.y - cible.y) / Mathf.Max(avant.y - e.p.y, 1e-5f);
                        res.impact = Vector3.Lerp(avant, e.p, Mathf.Clamp01(f));
                        res.tempsVol = t;
                        tombe = true;
                        break;
                    }
                }

                if (!tombe) return res;

                Vector3 erreur = cible - res.impact;
                erreur.y = 0f;
                if (erreur.sqrMagnitude < 0.0004f) break;
                visee += erreur;
            }

            bool memeCamp = depart.x * cible.x > 0f;
            res.valide = memeCamp || (traverse && res.margeFilet > 0.012f);
            return res;
        }

        /// <summary>
        /// Calcule un service réglementaire : la balle rebondit d'abord dans
        /// le camp du serveur, passe le filet sans le toucher, puis rebondit
        /// dans le camp adverse. Plusieurs services sont simulés, et l'on
        /// garde celui qui retombe le plus près de la profondeur demandée
        /// (0 = court, 1 = long).
        /// </summary>
        public static bool ResoudreService(Vector3 depart, int cote, float zCible, float profondeur,
                                           float lift, out Vector3 v, out Vector3 w)
        {
            float s = ConfigJeu.Signe(cote);
            float xVoulu = -s * Mathf.Lerp(0.35f, ConfigJeu.DEMI_LONGUEUR - 0.15f, Mathf.Clamp01(profondeur));
            bool trouve = false;
            float meilleurEcart = float.PositiveInfinity;
            v = Vector3.zero;
            w = Vector3.zero;

            for (int i = 0; i < 5; i++)
            {
                float x1 = s * (0.40f + 0.14f * i);
                for (int j = 0; j < 5; j++)
                {
                    float vitesse = 3.6f + 0.55f * j;

                    // Le premier rebond est placé sur la droite qui mène à la cible.
                    float f = (x1 - depart.x) / (xVoulu - depart.x);
                    float z1 = Mathf.Lerp(depart.z, zCible, f);
                    ResultatTir tir = ResoudreTir(depart, new Vector3(x1, 0f, z1), vitesse, lift, 0f, DT);

                    EtatBalle e = new EtatBalle();
                    e.p = depart;
                    e.v = tir.v;
                    e.w = tir.w;

                    int etape = 0;
                    bool bon = false;
                    Vector3 second = Vector3.zero;
                    for (int k = 0; k < 300; k++)
                    {
                        Vector3 c;
                        TypeContact contact = Pas(ref e, DT, out c);
                        if (contact == TypeContact.Aucun) continue;
                        if (contact != TypeContact.Table) break;
                        if (etape == 0 && c.x * s > 0f)
                        {
                            etape = 1;
                        }
                        else if (etape == 1 && c.x * s < 0f)
                        {
                            bon = true;
                            second = c;
                            break;
                        }
                        else
                        {
                            break;
                        }
                    }

                    if (!bon) continue;
                    if (Mathf.Abs(second.x) > ConfigJeu.DEMI_LONGUEUR - 0.10f) continue;
                    if (Mathf.Abs(second.z) > ConfigJeu.DEMI_LARGEUR - 0.08f) continue;

                    float ecart = Mathf.Abs(second.x - xVoulu) + Mathf.Abs(second.z - zCible);
                    if (ecart < meilleurEcart)
                    {
                        meilleurEcart = ecart;
                        v = tir.v;
                        w = tir.w;
                        trouve = true;
                    }
                }
            }
            return trouve;
        }
    }
}
