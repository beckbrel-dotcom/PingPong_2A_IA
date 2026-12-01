using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PingPongIA
{
    /// <summary>
    /// Petite boîte à outils pour construire l'interface par le code :
    /// canvas, panneaux arrondis, textes, boutons. Les images (coins
    /// arrondis, disques) sont dessinées par le code.
    /// </summary>
    public static class OutilsUI
    {
        public static readonly Color FOND = new Color(0.03f, 0.04f, 0.08f, 0.82f);
        public static readonly Color FOND_CLAIR = new Color(1f, 1f, 1f, 0.07f);
        public static readonly Color TEXTE = new Color(0.93f, 0.95f, 1f);
        public static readonly Color TEXTE_DISCRET = new Color(0.62f, 0.68f, 0.80f);
        public static readonly Color ACCENT = new Color(1f, 0.78f, 0.25f);

        private static Font _police;
        private static Sprite _arrondi;
        private static Sprite _disque;
        private static Sprite _cadre;

        /// <summary>Cadre arrondi évidé (seulement le bord), étirable : il entoure le bouton sélectionné.</summary>
        public static Sprite SpriteCadre()
        {
            if (_cadre != null) return _cadre;
            const int taille = 64;
            const float rayon = 22f, epaisseur = 5f;
            Texture2D t = new Texture2D(taille, taille, TextureFormat.RGBA32, false);
            Color[] px = new Color[taille * taille];
            for (int y = 0; y < taille; y++)
            {
                for (int x = 0; x < taille; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Max(rayon - (x + 0.5f), (x + 0.5f) - (taille - rayon)));
                    float dy = Mathf.Max(0f, Mathf.Max(rayon - (y + 0.5f), (y + 0.5f) - (taille - rayon)));
                    // Distance au bord extérieur du rectangle arrondi (positive vers l'intérieur).
                    float bordX = Mathf.Min(x + 0.5f, taille - (x + 0.5f));
                    float bordY = Mathf.Min(y + 0.5f, taille - (y + 0.5f));
                    float dedans = dx > 0f && dy > 0f ? rayon - Mathf.Sqrt(dx * dx + dy * dy) : Mathf.Min(bordX, bordY);
                    float a = Mathf.Clamp01(dedans + 0.5f) * Mathf.Clamp01(epaisseur - dedans + 0.5f);
                    px[y * taille + x] = new Color(1f, 1f, 1f, a);
                }
            }
            t.SetPixels(px);
            t.Apply();
            _cadre = Sprite.Create(t, new Rect(0, 0, taille, taille), new Vector2(0.5f, 0.5f), 100f, 0,
                                   SpriteMeshType.FullRect, new Vector4(26f, 26f, 26f, 26f));
            return _cadre;
        }

        public static Font Police
        {
            get
            {
                if (_police == null) _police = Resources.Load<Font>("Interface/Comfortaa-Bold");
                if (_police == null) _police = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return _police;
            }
        }

        /// <summary>Crée un canvas qui s'adapte à toutes les tailles d'écran (référence 1920 x 1080).</summary>
        public static Canvas CreerCanvas(string nom, Transform parent, int ordre)
        {
            GameObject go = new GameObject(nom, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = ordre;

            CanvasScaler echelle = go.AddComponent<CanvasScaler>();
            echelle.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            echelle.referenceResolution = new Vector2(1920f, 1080f);
            echelle.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            echelle.matchWidthOrHeight = 0.5f;

            go.AddComponent<GraphicRaycaster>();

            if (EventSystem.current == null && Object.FindObjectOfType<EventSystem>() == null)
            {
                GameObject evenements = new GameObject("EventSystem");
                evenements.AddComponent<EventSystem>();
                evenements.AddComponent<StandaloneInputModule>();
                evenements.AddComponent<GardeSelection>();
            }
            return canvas;
        }

        /// <summary>
        /// Place un élément. <paramref name="ancre"/> est le point de
        /// l'écran (ou du parent) auquel il s'accroche, de (0,0) en bas à
        /// gauche à (1,1) en haut à droite ; il sert aussi de pivot.
        /// </summary>
        public static RectTransform Placer(Component element, Vector2 ancre, Vector2 position, Vector2 taille)
        {
            RectTransform rt = element.GetComponent<RectTransform>();
            rt.anchorMin = ancre;
            rt.anchorMax = ancre;
            rt.pivot = ancre;
            rt.anchoredPosition = position;
            rt.sizeDelta = taille;
            return rt;
        }

        /// <summary>Comme <see cref="Placer"/>, avec un pivot différent de l'ancre.</summary>
        public static RectTransform Placer(Component element, Vector2 ancre, Vector2 pivot,
                                           Vector2 position, Vector2 taille)
        {
            RectTransform rt = Placer(element, ancre, position, taille);
            rt.pivot = pivot;
            rt.anchoredPosition = position;
            return rt;
        }

        public static RectTransform Etendre(Component element, float marge = 0f)
        {
            RectTransform rt = element.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(marge, marge);
            rt.offsetMax = new Vector2(-marge, -marge);
            return rt;
        }

        public static Image CreerPanneau(string nom, Transform parent, Color couleur, bool arrondi = true)
        {
            GameObject go = new GameObject(nom, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Image image = go.AddComponent<Image>();
            image.color = couleur;
            if (arrondi)
            {
                image.sprite = SpriteArrondi();
                image.type = Image.Type.Sliced;
            }
            image.raycastTarget = false;
            return image;
        }

        public static Image CreerDisque(string nom, Transform parent, Color couleur)
        {
            Image image = CreerPanneau(nom, parent, couleur, false);
            image.sprite = SpriteDisque();
            return image;
        }

        public static Text CreerTexte(string nom, Transform parent, string contenu, int taille, Color couleur,
                                      TextAnchor alignement = TextAnchor.MiddleCenter)
        {
            GameObject go = new GameObject(nom, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Text texte = go.AddComponent<Text>();
            texte.font = Police;
            texte.text = contenu;
            texte.fontSize = taille;
            texte.color = couleur;
            texte.alignment = alignement;
            texte.horizontalOverflow = HorizontalWrapMode.Wrap;
            texte.verticalOverflow = VerticalWrapMode.Overflow;
            texte.raycastTarget = false;
            texte.supportRichText = true;
            return texte;
        }

        /// <summary>Ajoute une ombre portée, pour qu'un texte reste lisible sur la scène 3D.</summary>
        public static void Ombrer(Text texte)
        {
            Shadow ombre = texte.gameObject.AddComponent<Shadow>();
            ombre.effectColor = new Color(0f, 0f, 0f, 0.75f);
            ombre.effectDistance = new Vector2(2.5f, -2.5f);
        }

        public static Button CreerBouton(string nom, Transform parent, string libelle, int taille,
                                         Color fond, Color couleurTexte, UnityEngine.Events.UnityAction action)
        {
            Image image = CreerPanneau(nom, parent, Color.white);
            image.raycastTarget = true;

            Button bouton = image.gameObject.AddComponent<Button>();
            bouton.targetGraphic = image;
            ColorBlock couleurs = bouton.colors;
            couleurs.normalColor = fond;
            couleurs.highlightedColor = Color.Lerp(fond, Color.white, 0.25f);
            couleurs.pressedColor = Color.Lerp(fond, Color.black, 0.25f);
            couleurs.selectedColor = Color.Lerp(fond, Color.white, 0.22f);
            couleurs.fadeDuration = 0.08f;
            bouton.colors = couleurs;
            // Navigation au clavier et à la manette : flèches, Entrée, stick, bouton A.
            Navigation navigation = bouton.navigation;
            navigation.mode = Navigation.Mode.Automatic;
            bouton.navigation = navigation;
            image.gameObject.AddComponent<SurbrillanceSelection>();
            if (action != null) bouton.onClick.AddListener(action);

            Text texte = CreerTexte("Texte", image.transform, libelle, taille, couleurTexte);
            Etendre(texte);
            return bouton;
        }

        /// <summary>Ce bouton sera sélectionné d'office à l'ouverture de son écran.</summary>
        public static void ParDefaut(Component bouton, float delai = 0f)
        {
            bouton.gameObject.AddComponent<SelectionParDefaut>().delai = delai;
        }

        /// <summary>Retire un bouton de la navigation au clavier (il reste cliquable).</summary>
        public static void HorsNavigation(Selectable bouton)
        {
            Navigation navigation = bouton.navigation;
            navigation.mode = Navigation.Mode.None;
            bouton.navigation = navigation;
        }

        // ------------------------------------------------------------------
        // Images dessinées par le code
        // ------------------------------------------------------------------

        /// <summary>Carré aux coins arrondis, étirable sans déformer les coins.</summary>
        public static Sprite SpriteArrondi()
        {
            if (_arrondi != null) return _arrondi;
            const int taille = 64;
            const float rayon = 18f;
            Texture2D t = new Texture2D(taille, taille, TextureFormat.RGBA32, false);
            Color[] px = new Color[taille * taille];
            for (int y = 0; y < taille; y++)
            {
                for (int x = 0; x < taille; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Max(rayon - (x + 0.5f), (x + 0.5f) - (taille - rayon)));
                    float dy = Mathf.Max(0f, Mathf.Max(rayon - (y + 0.5f), (y + 0.5f) - (taille - rayon)));
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    px[y * taille + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(rayon - d + 0.5f));
                }
            }
            t.SetPixels(px);
            t.Apply();
            _arrondi = Sprite.Create(t, new Rect(0, 0, taille, taille), new Vector2(0.5f, 0.5f), 100f, 0,
                                     SpriteMeshType.FullRect, new Vector4(24f, 24f, 24f, 24f));
            return _arrondi;
        }

        public static Sprite SpriteDisque()
        {
            if (_disque != null) return _disque;
            const int taille = 64;
            Texture2D t = new Texture2D(taille, taille, TextureFormat.RGBA32, false);
            Color[] px = new Color[taille * taille];
            float c = taille * 0.5f;
            for (int y = 0; y < taille; y++)
            {
                for (int x = 0; x < taille; x++)
                {
                    float d = Mathf.Sqrt((x + 0.5f - c) * (x + 0.5f - c) + (y + 0.5f - c) * (y + 0.5f - c));
                    px[y * taille + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(c - 1f - d + 0.5f));
                }
            }
            t.SetPixels(px);
            t.Apply();
            _disque = Sprite.Create(t, new Rect(0, 0, taille, taille), new Vector2(0.5f, 0.5f), 100f);
            return _disque;
        }
    }
}
