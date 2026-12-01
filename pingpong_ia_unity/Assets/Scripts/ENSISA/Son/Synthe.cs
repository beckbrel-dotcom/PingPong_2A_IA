using UnityEngine;

namespace PingPongIA
{
    /// <summary>
    /// Sons de synthèse du jeu (aucun fichier son, sauf la voix du speaker).
    ///
    /// Chaque son passe par <see cref="Finaliser"/> : retrait de la
    /// composante continue, fondu très court au début et à la fin (sinon le
    /// haut-parleur « claque » quand le son démarre ou s'arrête net), et
    /// limiteur doux (pas d'écrêtage numérique, qui grésille).
    ///
    /// Les bruits de balle sont faits comme une vraie balle de celluloïd :
    /// un choc très bref (bruit) qui fait résonner deux ou trois fréquences
    /// (filtres résonants), plus un « corps » grave pour la raquette ou la
    /// table. C'est ce qui donne le « toc » au lieu d'un bip électronique.
    /// </summary>
    public static class Synthe
    {
        public const int F = 44100;

        // ------------------------------------------------------------------
        // Outils
        // ------------------------------------------------------------------

        /// <summary>Filtre biquadratique (passe-bande ou passe-bas).</summary>
        private struct Filtre
        {
            private float b0, b1, b2, a1, a2, x1, x2, y1, y2;

            public static Filtre PasseBande(float frequence, float q)
            {
                float w = 2f * Mathf.PI * frequence / F;
                float alpha = Mathf.Sin(w) / (2f * q);
                float a0 = 1f + alpha;
                Filtre f = new Filtre();
                f.b0 = alpha / a0;
                f.b1 = 0f;
                f.b2 = -alpha / a0;
                f.a1 = -2f * Mathf.Cos(w) / a0;
                f.a2 = (1f - alpha) / a0;
                return f;
            }

            public static Filtre PasseBas(float frequence, float q = 0.707f)
            {
                float w = 2f * Mathf.PI * frequence / F;
                float alpha = Mathf.Sin(w) / (2f * q);
                float cw = Mathf.Cos(w);
                float a0 = 1f + alpha;
                Filtre f = new Filtre();
                f.b0 = (1f - cw) * 0.5f / a0;
                f.b1 = (1f - cw) / a0;
                f.b2 = (1f - cw) * 0.5f / a0;
                f.a1 = -2f * cw / a0;
                f.a2 = (1f - alpha) / a0;
                return f;
            }

            public float Pas(float x)
            {
                float y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1; x1 = x;
                y2 = y1; y1 = y;
                return y;
            }
        }

        /// <summary>
        /// Nettoie un son : composante continue, fondus anti-clic, niveau.
        /// <paramref name="pic"/> &gt; 0 : le son est ramené à ce niveau de crête.
        /// </summary>
        public static void Finaliser(float[] d, float pic = 0f, float fonduEntree = 0.0015f, float fonduSortie = 0.012f)
        {
            int n = d.Length;
            if (n == 0) return;

            // Passe-haut à 25 Hz : retire la composante continue (bruit sourd à l'arrêt).
            float rc = 1f / (2f * Mathf.PI * 25f), dt = 1f / F, a = rc / (rc + dt);
            float xPrec = 0f, yPrec = 0f;
            for (int i = 0; i < n; i++)
            {
                float y = a * (yPrec + d[i] - xPrec);
                xPrec = d[i];
                yPrec = y;
                d[i] = y;
            }

            // Fondus (courbe en cosinus : pas d'angle, donc pas de clic).
            int ne = Mathf.Min(n / 4, Mathf.CeilToInt(fonduEntree * F));
            for (int i = 0; i < ne; i++) d[i] *= 0.5f - 0.5f * Mathf.Cos(Mathf.PI * i / ne);
            int ns = Mathf.Min(n / 2, Mathf.CeilToInt(fonduSortie * F));
            for (int i = 0; i < ns; i++) d[n - 1 - i] *= 0.5f - 0.5f * Mathf.Cos(Mathf.PI * i / ns);

            // Niveau.
            if (pic > 0f)
            {
                float max = 0f;
                for (int i = 0; i < n; i++) max = Mathf.Max(max, Mathf.Abs(d[i]));
                if (max > 1e-6f)
                {
                    float g = pic / max;
                    for (int i = 0; i < n; i++) d[i] *= g;
                }
            }

            // Limiteur doux au-dessus de 0,8 (jamais d'écrêtage brutal).
            for (int i = 0; i < n; i++)
            {
                float x = d[i], ax = Mathf.Abs(x);
                if (ax > 0.8f) d[i] = Mathf.Sign(x) * (0.8f + 0.2f * (float)System.Math.Tanh((ax - 0.8f) / 0.2f));
            }
        }

        private static AudioClip Clip(string nom, float[] d, float pic = 0f)
        {
            Finaliser(d, pic);
            AudioClip c = AudioClip.Create(nom, d.Length, 1, F, false);
            c.SetData(d, 0);
            return c;
        }

        private static float Bruit(System.Random alea)
        {
            return (float)(alea.NextDouble() * 2.0 - 1.0);
        }

        /// <summary>
        /// Impact d'une balle : un choc (bruit très bref) excite des résonances,
        /// plus un « corps » grave amorti.
        /// </summary>
        private static float[] Impact(int graine, float duree, float[] resonances, float[] q, float[] gains,
                                      float dureeChoc, float corps, float gainCorps, float extinctionCorps,
                                      float extinction)
        {
            int n = Mathf.CeilToInt(duree * F);
            float[] d = new float[n];
            System.Random alea = new System.Random(graine);
            Filtre[] filtres = new Filtre[resonances.Length];
            for (int k = 0; k < filtres.Length; k++) filtres[k] = Filtre.PasseBande(resonances[k], q[k]);

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / F;
                // Choc : une demi-sinusoïde de bruit, très courte.
                float choc = t < dureeChoc ? Bruit(alea) * Mathf.Sin(Mathf.PI * t / dureeChoc) : 0f;
                float s = 0f;
                for (int k = 0; k < filtres.Length; k++) s += filtres[k].Pas(choc) * gains[k];
                s *= Mathf.Exp(-t * extinction);
                float c = Mathf.Sin(2f * Mathf.PI * corps * t) * Mathf.Exp(-t * extinctionCorps)
                          * Mathf.Clamp01(t * 2000f);
                d[i] = s + c * gainCorps;
            }
            return d;
        }

        // ------------------------------------------------------------------
        // Sons du match
        // ------------------------------------------------------------------

        /// <summary>« Toc » de la balle sur la raquette (bois + caoutchouc).</summary>
        public static AudioClip Raquette()
        {
            float[] d = Impact(1, 0.11f, new[] { 1250f, 2350f, 3900f }, new[] { 7f, 9f, 6f },
                               new[] { 1.0f, 0.8f, 0.35f }, 0.0012f, 310f, 0.10f, 70f, 48f);
            return Clip("Raquette", d, 0.85f);
        }

        /// <summary>« Tic » sec et clair de la balle sur la table.</summary>
        public static AudioClip Table()
        {
            float[] d = Impact(2, 0.10f, new[] { 1900f, 3300f, 5200f }, new[] { 8f, 10f, 6f },
                               new[] { 0.7f, 1.0f, 0.35f }, 0.0008f, 165f, 0.14f, 55f, 60f);
            return Clip("Table", d, 0.85f);
        }

        /// <summary>Rebond plus sourd sur le sol de la salle.</summary>
        public static AudioClip Sol()
        {
            float[] d = Impact(3, 0.10f, new[] { 900f, 1700f }, new[] { 4f, 5f },
                               new[] { 1.0f, 0.6f }, 0.0015f, 95f, 0.25f, 45f, 55f);
            return Clip("Sol", d, 0.85f);
        }

        /// <summary>Balle dans le filet : un frottement étouffé.</summary>
        public static AudioClip Filet()
        {
            int n = Mathf.CeilToInt(0.20f * F);
            float[] d = new float[n];
            System.Random alea = new System.Random(4);
            Filtre bas = Filtre.PasseBas(1300f, 0.8f);
            Filtre bande = Filtre.PasseBande(420f, 1.5f);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / F;
                float e = Mathf.Clamp01(t * 250f) * Mathf.Exp(-t * 22f);
                float b = Bruit(alea);
                d[i] = (bas.Pas(b) * 0.8f + bande.Pas(b) * 0.9f) * e;
            }
            return Clip("Filet", d, 0.8f);
        }

        /// <summary>Smash : frappe plus forte, plus de corps et un claquement.</summary>
        public static AudioClip Smash()
        {
            float[] d = Impact(5, 0.26f, new[] { 1000f, 2100f, 3600f }, new[] { 5f, 7f, 5f },
                               new[] { 1.0f, 0.9f, 0.5f }, 0.0020f, 120f, 0.35f, 22f, 30f);
            // Un souffle grave qui suit la frappe (déplacement d'air).
            System.Random alea = new System.Random(6);
            Filtre bas = Filtre.PasseBas(500f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / F;
                d[i] += bas.Pas(Bruit(alea)) * 0.8f * Mathf.Clamp01(t * 300f) * Mathf.Exp(-t * 14f);
            }
            return Clip("Smash", d, 0.9f);
        }

        /// <summary>Balle sur une sphère flottante : un « bong » métallique.</summary>
        public static AudioClip Obstacle()
        {
            int n = Mathf.CeilToInt(0.6f * F);
            float[] d = new float[n];
            float[] rapports = { 1f, 1.47f, 2.09f, 2.76f };
            float[] gains = { 1f, 0.55f, 0.35f, 0.2f };
            float[] extinctions = { 7f, 10f, 14f, 20f };
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / F;
                float s = 0f;
                for (int k = 0; k < rapports.Length; k++)
                {
                    s += Mathf.Sin(2f * Mathf.PI * 520f * rapports[k] * t) * gains[k] * Mathf.Exp(-t * extinctions[k]);
                }
                d[i] = s * Mathf.Clamp01(t * 600f);
            }
            return Clip("Obstacle", d, 0.75f);
        }

        /// <summary>Clameur du public : des centaines de voix, pas un souffle.</summary>
        public static AudioClip Public(float duree, int graine)
        {
            int n = Mathf.CeilToInt(duree * F);
            float[] d = new float[n];
            System.Random alea = new System.Random(graine);

            // Trois bandes de « voix » (formants), chacune modulée par une
            // enveloppe lente et aléatoire : on entend une foule, pas du bruit blanc.
            float[] centres = { 450f, 950f, 1900f };
            float[] qs = { 1.2f, 1.6f, 2.2f };
            float[] poids = { 1f, 0.75f, 0.35f };
            Filtre[] bandes = new Filtre[3];
            float[] modulation = new float[3];
            float[] cible = new float[3];
            for (int k = 0; k < 3; k++)
            {
                bandes[k] = Filtre.PasseBande(centres[k], qs[k]);
                modulation[k] = cible[k] = 0.7f;
            }
            Filtre doux = Filtre.PasseBas(3500f);

            float montee = 0.25f, descente = duree * 0.55f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / F;
                float b = Bruit(alea);
                float s = 0f;
                for (int k = 0; k < 3; k++)
                {
                    if (i % 2205 == 0) cible[k] = 0.45f + (float)alea.NextDouble() * 0.55f;   // 20 fois par seconde
                    modulation[k] += (cible[k] - modulation[k]) * 0.0006f;
                    s += bandes[k].Pas(b) * poids[k] * modulation[k];
                }
                float e = Mathf.SmoothStep(0f, 1f, t / montee);
                float fin = duree - t;
                if (fin < descente) e *= Mathf.SmoothStep(0f, 1f, fin / descente);
                d[i] = doux.Pas(s) * e;
            }
            return Clip("Public", d, 0.7f);
        }

        /// <summary>
        /// Applaudissements : une soixantaine de spectateurs qui frappent dans
        /// leurs mains, chacun à son rythme. Chaque claquement est un bruit
        /// très bref, filtré autour d'une fréquence propre à la personne.
        /// </summary>
        public static AudioClip Applaudissements(float duree, int graine)
        {
            int n = Mathf.CeilToInt(duree * F);
            float[] d = new float[n];
            System.Random alea = new System.Random(graine);
            int longueur = (int)(0.02f * F);      // un claquement dure 20 ms
            const int SPECTATEURS = 60;

            for (int p = 0; p < SPECTATEURS; p++)
            {
                float rythme = 3.5f + (float)alea.NextDouble() * 2.5f;   // claquements par seconde
                float centre = 900f + (float)alea.NextDouble() * 1800f;   // mains plus ou moins creuses
                float force = 0.5f + (float)alea.NextDouble() * 0.5f;
                float t = (float)alea.NextDouble() * 0.4f;              // tout le monde ne commence pas ensemble
                while (t < duree)
                {
                    Filtre f = Filtre.PasseBande(centre * (0.9f + 0.2f * (float)alea.NextDouble()), 1.4f);
                    int debut = (int)(t * F);
                    for (int i = 0; i < longueur && debut + i < n; i++)
                    {
                        float e = Mathf.Exp(-i / (0.0035f * F));
                        d[debut + i] += f.Pas(Bruit(alea) * e) * force;
                    }
                    t += (1f / rythme) * (0.85f + 0.3f * (float)alea.NextDouble());
                }
            }

            // Enveloppe : ça démarre vite, ça dure, ça s'éteint doucement.
            float montee = 0.3f, descente = duree * 0.45f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / F;
                float e = Mathf.SmoothStep(0f, 1f, t / montee);
                float fin = duree - t;
                if (fin < descente) e *= Mathf.SmoothStep(0f, 1f, fin / descente);
                d[i] *= e;
            }
            return Clip("Applaudissements", d, 0.7f);
        }

        // ------------------------------------------------------------------
        // Sons des shows et du générique
        // ------------------------------------------------------------------

        /// <summary>Claquement de foudre : un bruit sec qui roule.</summary>
        public static AudioClip Foudre()
        {
            int n = (int)(0.7f * F);
            float[] d = new float[n];
            System.Random alea = new System.Random(11);
            Filtre grave = Filtre.PasseBas(300f);
            Filtre sec = Filtre.PasseBas(6000f);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / F;
                float bruit = Bruit(alea);
                float claque = sec.Pas(bruit) * Mathf.Exp(-t * 38f);
                float roule = grave.Pas(bruit) * 3f * Mathf.Exp(-t * 6f);
                d[i] = (claque + roule) * 0.6f;
            }
            return Clip("Foudre", d, 0.8f);
        }

        /// <summary>Notes cristallines qui s'enchaînent.</summary>
        public static AudioClip Carillon(float[] notes, float ecart)
        {
            int pas = (int)(ecart * F);
            int n = pas * notes.Length + F / 2;
            float[] d = new float[n];
            for (int k = 0; k < notes.Length; k++)
            {
                for (int i = 0; i < n - k * pas; i++)
                {
                    float t = (float)i / F;
                    float e = Mathf.Exp(-t * 7f) * Mathf.Clamp01(t * 200f);
                    d[k * pas + i] += (Mathf.Sin(2f * Mathf.PI * notes[k] * t) +
                                       0.25f * Mathf.Sin(2f * Mathf.PI * notes[k] * 2f * t)) * e * 0.2f;
                }
            }
            return Clip("Carillon", d, 0.7f);
        }

        /// <summary>Son qui monte (virtualisation, entrée d'un titre).</summary>
        public static AudioClip Montee(float duree, float f0, float f1)
        {
            int n = (int)(duree * F);
            float[] d = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float f = Mathf.Lerp(f0, f1, t * t);
                phase += 2f * Mathf.PI * f / F;
                float e = Mathf.Sin(Mathf.PI * t);
                // Quinte juste (x 1,5) calculée sur sa propre phase : pas de battement.
                d[i] = (Mathf.Sin(phase) + 0.35f * Mathf.Sin(phase * 1.5f)) * e * 0.28f;
            }
            return Clip("Montee", d, 0.6f);
        }

        /// <summary>Explosion sourde suivie d'un crépitement.</summary>
        public static AudioClip Explosion(float duree)
        {
            int n = (int)(duree * F);
            float[] d = new float[n];
            System.Random alea = new System.Random(5);
            Filtre grave = Filtre.PasseBas(220f);
            Filtre crepitement = Filtre.PasseBande(2200f, 2f);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / F;
                float bruit = Bruit(alea);
                float boum = Mathf.Sin(2f * Mathf.PI * (90f - 30f * t) * t) * Mathf.Exp(-t * 7f) * Mathf.Clamp01(t * 500f);
                // Crépitement : des petites impulsions filtrées (et non des
                // échantillons isolés au maximum, qui faisaient des clics secs).
                float impulsion = alea.NextDouble() < 0.004 ? Bruit(alea) * 6f : 0f;
                float crepite = crepitement.Pas(impulsion) * Mathf.Exp(-t * 3.5f);
                d[i] = boum * 0.7f + grave.Pas(bruit) * 2.2f * Mathf.Exp(-t * 9f) + crepite * 0.3f;
            }
            return Clip("Explosion", d, 0.85f);
        }
    }
}
