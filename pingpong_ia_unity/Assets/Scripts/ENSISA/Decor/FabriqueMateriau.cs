using UnityEngine;

namespace PingPongIA
{
    /// <summary>
    /// Fabrique de matériaux du jeu.
    ///
    /// Point technique : dans un build, Unity n'embarque que les variantes
    /// de shader utilisées par un asset du projet. Comme le jeu est construit
    /// par le code, des matériaux de référence sont placés dans
    /// <c>Assets/Resources/</c> (voir <c>BuildLinux.CreerMateriauxRessources</c>) ;
    /// les matériaux du jeu en sont des copies.
    /// </summary>
    public static class FabriqueMateriau
    {
        public const string SHADER_LIT = "Universal Render Pipeline/Lit";
        public const string SHADER_UNLIT = "Universal Render Pipeline/Unlit";
        public const string SHADER_PARTICULES = "Universal Render Pipeline/Particles/Unlit";

        public const string RESOURCE_LIT = "M_Lit";
        public const string RESOURCE_UNLIT = "M_Unlit";
        public const string RESOURCE_ADDITIF = "M_ParticuleAdditif";

        private static Texture2D _point;
        private static Texture2D _anneau;

        private static Material Copier(string ressource, string shader)
        {
            Material reference = Resources.Load<Material>(ressource);
            if (reference != null) return new Material(reference);

            Shader s = Shader.Find(shader);
            if (s == null)
            {
                Debug.LogWarning("Shader introuvable : " + shader);
                s = Shader.Find("Sprites/Default");
            }
            Material m = new Material(s);
            if (ressource == RESOURCE_ADDITIF) ConfigurerAdditif(m);
            return m;
        }

        /// <summary>Matériau éclairé (table, sol, murs...).</summary>
        public static Material Creer(Color couleur, float metal = 0f, float lisse = 0.4f)
        {
            Material m = Copier(RESOURCE_LIT, SHADER_LIT);
            m.SetColor("_BaseColor", couleur);
            m.SetFloat("_Smoothness", lisse);
            m.SetFloat("_Metallic", metal);
            return m;
        }

        /// <summary>
        /// Matériau lumineux : sa couleur dépasse le blanc (HDR), ce qui le
        /// fait rayonner grâce au « bloom » du post-traitement.
        /// </summary>
        public static Material CreerLueur(Color couleur, float intensite)
        {
            Material m = Copier(RESOURCE_UNLIT, SHADER_UNLIT);
            RegleLueur(m, couleur, intensite);
            return m;
        }

        public static void RegleLueur(Material m, Color couleur, float intensite)
        {
            m.SetColor("_BaseColor", new Color(couleur.r * intensite, couleur.g * intensite,
                                               couleur.b * intensite, 1f));
        }

        /// <summary>Matériau de particules additif (étincelles, traînée, ondes).</summary>
        public static Material CreerAdditif(bool anneau = false)
        {
            Material m = Copier(RESOURCE_ADDITIF, SHADER_PARTICULES);
            m.SetTexture("_BaseMap", anneau ? TextureAnneau() : TexturePoint());
            m.SetColor("_BaseColor", Color.white);
            return m;
        }

        /// <summary>Règle un matériau de particules en transparence additive.</summary>
        public static void ConfigurerAdditif(Material m)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 2f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_ColorMode", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHATEST_ON");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }

        /// <summary>Petit disque flou, dessiné par le code.</summary>
        public static Texture2D TexturePoint()
        {
            if (_point != null) return _point;
            _point = Dessiner(64, (d) => Mathf.Pow(Mathf.Clamp01(1f - d), 2.2f));
            return _point;
        }

        /// <summary>Anneau fin, pour les ondes de choc.</summary>
        public static Texture2D TextureAnneau()
        {
            if (_anneau != null) return _anneau;
            _anneau = Dessiner(128, (d) => Mathf.Clamp01(1f - Mathf.Abs(d - 0.82f) / 0.12f));
            return _anneau;
        }

        // --- Formes des effets spéciaux (cœurs, étoiles, traits d'éclair) --------

        private static Texture2D _coeur, _etoile, _trait;

        /// <summary>Matériau de particules additif avec une forme donnée.</summary>
        public static Material CreerAdditif(Texture2D forme)
        {
            Material m = Copier(RESOURCE_ADDITIF, SHADER_PARTICULES);
            m.SetTexture("_BaseMap", forme);
            m.SetColor("_BaseColor", Color.white);
            return m;
        }

        /// <summary>Un cœur plein, au bord doux.</summary>
        public static Texture2D TextureCoeur()
        {
            if (_coeur != null) return _coeur;
            _coeur = Dessiner2D(128, (x, y) =>
            {
                // Courbe classique du cœur : (x² + y² - 1)³ - x² y³ = 0.
                float px = x * 1.25f, py = y * 1.25f + 0.15f;
                float a = px * px + py * py - 1f;
                float f = a * a * a - px * px * py * py * py;
                float plein = Mathf.Clamp01(-f * 14f);
                float halo = Mathf.Clamp01(1f - f * 1.6f) * 0.28f;
                return Mathf.Clamp01(plein + (f > 0f ? halo * Mathf.Clamp01(1.2f - Mathf.Sqrt(x * x + y * y)) : 0f));
            });
            return _coeur;
        }

        /// <summary>Une étoile à quatre branches fines, qui scintille.</summary>
        public static Texture2D TextureEtoile()
        {
            if (_etoile != null) return _etoile;
            _etoile = Dessiner2D(128, (x, y) =>
            {
                float ax = Mathf.Abs(x), ay = Mathf.Abs(y);
                float branches = Mathf.Clamp01(1f - (ax * ay * 26f + (ax + ay) * 0.85f));
                float coeur = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y) * 2.4f), 2f);
                return Mathf.Clamp01(branches * branches * 1.6f + coeur);
            });
            return _etoile;
        }

        /// <summary>Un trait lumineux : plein au centre, doux sur les bords (éclairs, faisceaux).</summary>
        public static Texture2D TextureTrait()
        {
            if (_trait != null) return _trait;
            _trait = Dessiner2D(32, (x, y) => Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(y)), 1.6f));
            return _trait;
        }

        /// <summary>Dessine une texture blanche dont l'opacité dépend de (x, y) dans [-1, 1].</summary>
        public static Texture2D Dessiner2D(int taille, System.Func<float, float, float> opacite)
        {
            Texture2D t = new Texture2D(taille, taille, TextureFormat.RGBA32, true);
            t.wrapMode = TextureWrapMode.Clamp;
            Color[] px = new Color[taille * taille];
            float c = (taille - 1) * 0.5f;
            for (int y = 0; y < taille; y++)
            {
                for (int x = 0; x < taille; x++)
                {
                    px[y * taille + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(opacite((x - c) / c, (y - c) / c)));
                }
            }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        private static readonly System.Collections.Generic.Dictionary<Texture2D, Sprite> _sprites =
            new System.Collections.Generic.Dictionary<Texture2D, Sprite>();

        /// <summary>La même forme, utilisable dans l'interface.</summary>
        public static Sprite EnSprite(Texture2D forme)
        {
            Sprite sp;
            if (_sprites.TryGetValue(forme, out sp) && sp != null) return sp;
            sp = UnityEngine.Sprite.Create(forme, new Rect(0, 0, forme.width, forme.height), new Vector2(0.5f, 0.5f), 100f);
            _sprites[forme] = sp;
            return sp;
        }

        private static Texture2D Dessiner(int taille, System.Func<float, float> intensite)
        {
            Texture2D t = new Texture2D(taille, taille, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            Color[] px = new Color[taille * taille];
            float c = (taille - 1) * 0.5f;
            for (int y = 0; y < taille; y++)
            {
                for (int x = 0; x < taille; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                    float a = Mathf.Clamp01(intensite(d));
                    px[y * taille + x] = new Color(1f, 1f, 1f, a);
                }
            }
            t.SetPixels(px);
            t.Apply();
            return t;
        }
    }
}
