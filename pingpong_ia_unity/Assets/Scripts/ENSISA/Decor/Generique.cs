using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PingPongIA
{
    /// <summary>
    /// Le générique d'ouverture, juste après le logo Unity : « Projet
    /// ENSISA », les étudiants et l'encadrant, avec un tunnel d'étoiles, des
    /// anneaux de lumière, une balle qui traverse l'écran et fait éclater le
    /// titre, des éclairs, des gerbes de cœurs et d'étoiles. Tout est dessiné
    /// par le code. N'importe quelle touche (ou bouton de manette) le passe.
    /// </summary>
    public class Generique : MonoBehaviour
    {
        public System.Action surFin;

        private const float DUREE = 10.5f;
        private const float FONDU = 0.9f;

        private static readonly Color CYAN = new Color(0.25f, 0.9f, 1f);
        private static readonly Color ROSE = new Color(1f, 0.3f, 0.62f);
        private static readonly Color OR = new Color(1f, 0.8f, 0.25f);
        private static readonly Color VIOLET = new Color(0.65f, 0.4f, 1f);

        private class Grain
        {
            public RectTransform rt;
            public Image image;
            public Vector2 p, v;
            public float vie, duree, taille, rotation, vr, gravite;
            public Color couleur;
        }

        private class Ligne
        {
            public Text texte, ombreA, ombreB;
            public RectTransform rt;
            public float debut;
            public Vector2 position;
            public float cote;      // -1 : arrive de la gauche, 1 : de la droite, 0 : grossit sur place
            public Image trait;
            public bool lance;
        }

        private CanvasGroup _groupe;
        private RectTransform _racine;
        private readonly List<Grain> _grains = new List<Grain>();
        private int _grainSuivant;
        private readonly List<RectTransform> _etoiles = new List<RectTransform>();
        private readonly List<Vector3> _etoilesEtat = new List<Vector3>();   // angle, distance, vitesse
        private readonly List<Image> _etoilesImages = new List<Image>();
        private readonly List<RectTransform> _anneaux = new List<RectTransform>();
        private readonly List<Image> _anneauxImages = new List<Image>();
        private readonly List<Ligne> _lignes = new List<Ligne>();
        private readonly List<Image> _eclairs = new List<Image>();
        private readonly List<float> _eclairsVie = new List<float>();
        private Image _flash, _balle, _halo;
        private RectTransform _titreRt;
        private Text _titre, _titreA, _titreB;
        private float _t, _fin = -1f, _prochaineGerbe, _prochainEclair;
        private bool _impact;
        private LecteurSons _audio;
        private AudioClip _sonImpact, _sonMontee, _sonCarillon, _sonFoudre;

        // ------------------------------------------------------------------
        // Construction
        // ------------------------------------------------------------------

        private void Start()
        {
            Canvas canvas = OutilsUI.CreerCanvas("CanvasGenerique", transform, 500);
            _groupe = canvas.gameObject.AddComponent<CanvasGroup>();
            _racine = canvas.GetComponent<RectTransform>();
            Transform r = canvas.transform;

            Image fond = OutilsUI.CreerPanneau("Fond", r, new Color(0.012f, 0.014f, 0.045f, 1f), false);
            fond.raycastTarget = true;
            OutilsUI.Etendre(fond);

            Sprite point = FabriqueMateriau.EnSprite(FabriqueMateriau.TexturePoint());
            Sprite anneau = FabriqueMateriau.EnSprite(FabriqueMateriau.TextureAnneau());

            // Lueur centrale.
            _halo = Forme("Halo", r, point, new Color(0.25f, 0.3f, 0.9f, 0.35f), 1700f);

            // Tunnel d'étoiles : elles naissent au centre et filent vers les bords.
            System.Random alea = new System.Random(3);
            for (int i = 0; i < 150; i++)
            {
                Color c = Color.Lerp(Color.white, i % 3 == 0 ? CYAN : (i % 3 == 1 ? ROSE : VIOLET), 0.55f);
                Image e = Forme("Etoile", r, point, c, 10f);
                _etoiles.Add(e.rectTransform);
                _etoilesImages.Add(e);
                _etoilesEtat.Add(new Vector3((float)alea.NextDouble() * Mathf.PI * 2f, (float)alea.NextDouble(),
                                             0.25f + (float)alea.NextDouble() * 0.6f));
            }

            // Anneaux de lumière qui tournent et respirent.
            Color[] teintes = { CYAN, VIOLET, ROSE, OR };
            for (int i = 0; i < 4; i++)
            {
                Image a = Forme("Anneau", r, anneau, teintes[i], 500f + i * 330f);
                _anneaux.Add(a.rectTransform);
                _anneauxImages.Add(a);
            }

            // Éclairs (traits lumineux).
            for (int i = 0; i < 14; i++)
            {
                Image e = OutilsUI.CreerPanneau("Eclair", r, Color.white, false);
                e.rectTransform.pivot = new Vector2(0f, 0.5f);
                e.gameObject.SetActive(false);
                _eclairs.Add(e);
                _eclairsVie.Add(0f);
            }

            // Réserve de particules (points, cœurs, étoiles).
            Sprite[] formes =
            {
                point, FabriqueMateriau.EnSprite(FabriqueMateriau.TextureCoeur()),
                FabriqueMateriau.EnSprite(FabriqueMateriau.TextureEtoile())
            };
            for (int i = 0; i < 420; i++)
            {
                Image im = Forme("Grain", r, formes[i % 3], Color.white, 20f);
                im.gameObject.SetActive(false);
                Grain g = new Grain();
                g.rt = im.rectTransform;
                g.image = im;
                _grains.Add(g);
            }

            // Titre, avec deux reflets colorés qui se recalent (effet « glitch »).
            _titreB = Titre(r, "PROJET ENSISA", 150, ROSE);
            _titreA = Titre(r, "PROJET ENSISA", 150, CYAN);
            _titre = Titre(r, "PROJET ENSISA", 150, Color.white);
            _titreRt = _titre.rectTransform;

            Ajouter(r, "Intelligence artificielle et apprentissage par renforcement", 34,
                    new Color(0.75f, 0.82f, 1f), new Vector2(0f, 205f), 2.3f, 0f);
            Ajouter(r, "ÉTUDIANTS", 30, OR, new Vector2(0f, 105f), 3.0f, 0f);
            Ajouter(r, "Aminta DIOUF", 68, Color.white, new Vector2(0f, 30f), 3.4f, -1f);
            Ajouter(r, "Becker Obie Obolo", 68, Color.white, new Vector2(0f, -55f), 4.0f, 1f);
            Ajouter(r, "Mamadou Bobo DIALLO", 68, Color.white, new Vector2(0f, -140f), 4.6f, -1f);
            Ajouter(r, "ENCADRANT", 30, OR, new Vector2(0f, -245f), 5.6f, 0f);
            Ajouter(r, "Ali El Hadi Ismail Fawaz", 76, new Color(1f, 0.93f, 0.7f), new Vector2(0f, -325f), 6.0f, 0f);

            Text passer = OutilsUI.CreerTexte("Passer", r, "Appuyez sur une touche pour passer", 20,
                                              new Color(1f, 1f, 1f, 0.45f));
            OutilsUI.Placer(passer, new Vector2(0.5f, 0f), new Vector2(0f, 28f), new Vector2(700f, 30f));

            // La balle qui traverse l'écran.
            _balle = Forme("Balle", r, point, Color.white, 90f);

            _flash = OutilsUI.CreerPanneau("Flash", r, new Color(1f, 1f, 1f, 0f), false);
            OutilsUI.Etendre(_flash);

            _audio = gameObject.AddComponent<LecteurSons>();
            _audio.ignorerVolumeEcoute = true;
            _audio.volumeGeneral = 0.8f;
            _sonImpact = Synthe.Explosion(1.1f);
            _sonMontee = Synthe.Montee(1.5f, 110f, 1500f);
            _sonCarillon = Synthe.Carillon(new[] { 523f, 659f, 784f, 1047f, 1319f, 1568f, 2093f }, 0.08f);
            _sonFoudre = Synthe.Foudre();
            Son(_sonMontee, 0.5f, 1f);
        }

        private static Image Forme(string nom, Transform parent, Sprite sprite, Color couleur, float taille)
        {
            Image image = OutilsUI.CreerPanneau(nom, parent, couleur, false);
            image.sprite = sprite;
            OutilsUI.Placer(image, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(taille, taille));
            return image;
        }

        private static Text Titre(Transform parent, string contenu, int taille, Color couleur)
        {
            Text t = OutilsUI.CreerTexte("Titre", parent, contenu, taille, couleur);
            OutilsUI.Placer(t, new Vector2(0.5f, 0.5f), new Vector2(0f, 330f), new Vector2(1800f, 190f));
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            return t;
        }

        private void Ajouter(Transform parent, string contenu, int taille, Color couleur, Vector2 position,
                             float debut, float cote)
        {
            Ligne l = new Ligne();
            l.debut = debut;
            l.position = position;
            l.cote = cote;

            // Deux reflets colorés derrière le texte, puis le texte.
            l.ombreB = OutilsUI.CreerTexte("Reflet", parent, contenu, taille, ROSE);
            l.ombreA = OutilsUI.CreerTexte("Reflet", parent, contenu, taille, CYAN);
            l.texte = OutilsUI.CreerTexte("Texte", parent, contenu, taille, couleur);
            foreach (Text t in new[] { l.ombreB, l.ombreA, l.texte })
            {
                OutilsUI.Placer(t, new Vector2(0.5f, 0.5f), position, new Vector2(1700f, taille * 1.5f));
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                Color c = t.color;
                c.a = 0f;
                t.color = c;
            }
            l.rt = l.texte.rectTransform;

            if (cote != 0f)
            {
                l.trait = OutilsUI.CreerPanneau("Trait", parent, new Color(1f, 1f, 1f, 0f), false);
                OutilsUI.Placer(l.trait, new Vector2(0.5f, 0.5f), position + new Vector2(0f, -taille * 0.62f),
                                new Vector2(0f, 4f));
            }
            _lignes.Add(l);
        }

        // ------------------------------------------------------------------
        // Effets
        // ------------------------------------------------------------------

        private void Son(AudioClip clip, float volume, float hauteur)
        {
            if (_audio == null) return;
            // Chaque son a sa propre voix : changer la hauteur d'un son ne
            // déforme plus ceux qui sont encore en train de jouer.
            _audio.Jouer(clip, volume, hauteur, 0.05f);
        }

        private void Emettre(int forme, Vector2 position, Vector2 vitesse, Color couleur, float taille,
                             float duree, float gravite)
        {
            // On cherche une particule libre de la bonne forme (0 point, 1 cœur, 2 étoile).
            for (int k = 0; k < _grains.Count; k++)
            {
                _grainSuivant = (_grainSuivant + 1) % _grains.Count;
                Grain g = _grains[_grainSuivant];
                if (_grainSuivant % 3 != forme || g.vie > 0f) continue;
                g.p = position;
                g.v = vitesse;
                g.couleur = couleur;
                g.taille = taille;
                g.duree = duree;
                g.vie = duree;
                g.gravite = gravite;
                g.rotation = Random.Range(-25f, 25f);
                g.vr = forme == 0 ? 0f : Random.Range(-140f, 140f);
                g.image.gameObject.SetActive(true);
                return;
            }
        }

        private void Gerbe(int forme, Vector2 centre, Color couleur, int nombre, float vitesse, float taille)
        {
            for (int i = 0; i < nombre; i++)
            {
                float a = Random.value * Mathf.PI * 2f;
                Vector2 v = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * vitesse * Random.Range(0.25f, 1f);
                Emettre(forme, centre, v, Color.Lerp(couleur, Color.white, Random.value * 0.5f),
                        taille * Random.Range(0.5f, 1.3f), Random.Range(0.8f, 1.7f), 520f);
            }
        }

        /// <summary>Un éclair : une ligne brisée de traits lumineux entre deux points de l'écran.</summary>
        private void Eclair(Vector2 a, Vector2 b, Color couleur)
        {
            const int segments = 7;
            Vector2 precedent = a;
            float amplitude = (b - a).magnitude * 0.09f;
            for (int s = 1; s <= segments; s++)
            {
                Vector2 p = Vector2.Lerp(a, b, s / (float)segments);
                if (s < segments) p += Random.insideUnitCircle * amplitude;
                for (int i = 0; i < _eclairs.Count; i++)
                {
                    if (_eclairsVie[i] > 0f) continue;
                    Image e = _eclairs[i];
                    Vector2 d = p - precedent;
                    e.rectTransform.anchoredPosition = precedent;
                    e.rectTransform.sizeDelta = new Vector2(d.magnitude, 7f);
                    e.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                    e.color = Color.Lerp(couleur, Color.white, 0.6f);
                    e.gameObject.SetActive(true);
                    _eclairsVie[i] = 0.16f;
                    break;
                }
                precedent = p;
            }
        }

        private static void Alpha(Graphic g, float a)
        {
            Color c = g.color;
            c.a = a;
            g.color = c;
        }

        // ------------------------------------------------------------------
        // Animation
        // ------------------------------------------------------------------

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            _t += dt;
            float demiL = _racine.rect.width * 0.5f, demiH = _racine.rect.height * 0.5f;

            // Passer le générique, ou fin normale.
            if (_fin < 0f && ((_t > 0.8f && Entrees.Quelconque()) || _t >= DUREE)) _fin = _t;
            if (_fin >= 0f)
            {
                float f = (_t - _fin) / FONDU;
                _groupe.alpha = 1f - Mathf.Clamp01((f - 0.25f) / 0.75f);
                Alpha(_flash, Mathf.Clamp01(1f - Mathf.Abs(f - 0.25f) * 4f) * 0.9f);
                if (f >= 1f)
                {
                    ReglagesPartie.generique = false;
                    if (surFin != null) surFin();
                    Destroy(gameObject);
                    return;
                }
            }
            else
            {
                Alpha(_flash, Mathf.MoveTowards(_flash.color.a, 0f, dt * 2.6f));
            }

            // --- Tunnel d'étoiles ----------------------------------------------
            float elan = 1f + 2.5f * Mathf.Exp(-Mathf.Abs(_t - 1.7f) * 3f);   // accélère à l'impact
            float rayonMax = Mathf.Sqrt(demiL * demiL + demiH * demiH);
            for (int i = 0; i < _etoiles.Count; i++)
            {
                Vector3 e = _etoilesEtat[i];
                e.y += e.z * dt * elan * (0.25f + e.y * 1.6f);
                if (e.y > 1f) e.y = 0.02f;
                _etoilesEtat[i] = e;
                _etoiles[i].anchoredPosition = new Vector2(Mathf.Cos(e.x), Mathf.Sin(e.x)) * e.y * rayonMax;
                float taille = 3f + e.y * 20f;
                _etoiles[i].sizeDelta = new Vector2(taille * (1f + elan * 0.6f), taille);
                _etoiles[i].localRotation = Quaternion.Euler(0f, 0f, e.x * Mathf.Rad2Deg);
                Alpha(_etoilesImages[i], Mathf.Clamp01(e.y * 3f) * 0.9f);
            }

            // --- Anneaux ----------------------------------------------------------
            for (int i = 0; i < _anneaux.Count; i++)
            {
                float phase = Mathf.Repeat(_t * 0.22f + i * 0.25f, 1f);
                float taille = Mathf.Lerp(200f, 2600f, phase * phase);
                _anneaux[i].sizeDelta = new Vector2(taille, taille * 0.42f);   // vus en perspective
                _anneaux[i].anchoredPosition = new Vector2(0f, -demiH * 0.55f + phase * 60f);
                Alpha(_anneauxImages[i], Mathf.Sin(phase * Mathf.PI) * 0.75f);
            }
            _halo.rectTransform.sizeDelta = Vector2.one * (1500f + 250f * Mathf.Sin(_t * 2.1f));

            // --- La balle : deux rebonds, puis elle fait éclater le titre -----------
            const float tImpact = 1.7f;
            if (_t < tImpact)
            {
                float f = _t / tImpact;
                float x = Mathf.Lerp(-demiL - 80f, 0f, f);
                float rebond = Mathf.Abs(Mathf.Sin(f * Mathf.PI * 2.5f));
                float y = Mathf.Lerp(-demiH * 0.55f, 330f, f * f) + rebond * 260f * (1f - f * 0.5f);
                _balle.rectTransform.anchoredPosition = new Vector2(x, y);
                Emettre(0, new Vector2(x, y), Random.insideUnitCircle * 40f, Color.Lerp(OR, Color.white, 0.5f),
                        34f, 0.45f, 0f);
                if (rebond < 0.12f && Random.value < 0.6f)
                {
                    Gerbe(0, new Vector2(x, y - 30f), CYAN, 5, 420f, 14f);
                }
            }
            else if (!_impact)
            {
                _impact = true;
                _balle.gameObject.SetActive(false);
                Alpha(_flash, 0.95f);
                Vector2 c = new Vector2(0f, 330f);
                Gerbe(0, c, OR, 70, 1500f, 20f);
                Gerbe(2, c, CYAN, 40, 1200f, 54f);
                Gerbe(1, c, ROSE, 34, 1000f, 50f);
                for (int i = 0; i < 4; i++)
                {
                    Eclair(c, new Vector2(Random.Range(-demiL, demiL), Random.Range(-demiH, demiH)), CYAN);
                }
                Son(_sonImpact, 0.8f, 0.8f);
                Son(_sonCarillon, 0.6f, 1f);
            }

            // --- Titre : il arrive en grand et se cale, ses reflets se recalent --------
            float tt = _t - tImpact;
            if (tt < 0f)
            {
                Alpha(_titre, 0f); Alpha(_titreA, 0f); Alpha(_titreB, 0f);
            }
            else
            {
                float pose = 1f - Mathf.Exp(-tt * 7f);
                float echelle = Mathf.Lerp(3.2f, 1f, pose) * (1f + 0.025f * Mathf.Sin(_t * 3f));
                Vector2 p = new Vector2(0f, 330f);
                float ecart = (1f - pose) * 90f + 5f + 4f * Mathf.Sin(_t * 9f);
                // De temps en temps, un « glitch » décale brusquement les reflets.
                if (Mathf.Repeat(_t, 1.9f) < 0.07f) ecart += 28f;
                _titreRt.anchoredPosition = p;
                _titreA.rectTransform.anchoredPosition = p + new Vector2(-ecart, ecart * 0.25f);
                _titreB.rectTransform.anchoredPosition = p + new Vector2(ecart, -ecart * 0.25f);
                _titreRt.localScale = _titreA.rectTransform.localScale = _titreB.rectTransform.localScale =
                    Vector3.one * echelle;
                Alpha(_titre, Mathf.Clamp01(tt * 6f));
                Alpha(_titreA, 0.75f * Mathf.Clamp01(tt * 6f));
                Alpha(_titreB, 0.75f * Mathf.Clamp01(tt * 6f));
            }

            // --- Les lignes : étudiants et encadrant --------------------------------------
            foreach (Ligne l in _lignes)
            {
                float tl = _t - l.debut;
                if (tl < 0f) continue;
                float pose = 1f - Mathf.Exp(-tl * 8f);
                Vector2 p = l.position + new Vector2(l.cote * (1f - pose) * (demiL + 500f), 0f);
                float echelle = l.cote == 0f ? Mathf.Lerp(2.4f, 1f, pose) : 1f;
                float ecart = (1f - pose) * 60f + 3f;
                l.rt.anchoredPosition = p;
                l.ombreA.rectTransform.anchoredPosition = p + new Vector2(-ecart, 0f);
                l.ombreB.rectTransform.anchoredPosition = p + new Vector2(ecart, 0f);
                l.rt.localScale = l.ombreA.rectTransform.localScale = l.ombreB.rectTransform.localScale =
                    Vector3.one * echelle;
                float a = Mathf.Clamp01(tl * 5f);
                Alpha(l.texte, a);
                Alpha(l.ombreA, a * 0.6f);
                Alpha(l.ombreB, a * 0.6f);

                if (l.trait != null)
                {
                    // Un trait de lumière se déploie sous le nom.
                    float largeur = Mathf.Clamp01((tl - 0.15f) * 2.5f) * l.texte.preferredWidth;
                    l.trait.rectTransform.sizeDelta = new Vector2(largeur, 4f);
                    l.trait.color = new Color(CYAN.r, CYAN.g, CYAN.b, 0.9f * Mathf.Clamp01(tl * 4f));
                }

                if (!l.lance)
                {
                    l.lance = true;
                    bool nom = l.texte.fontSize >= 60;
                    if (nom)
                    {
                        // Chaque nom arrive avec sa gerbe : cœurs, étoiles, éclair.
                        Vector2 origine = l.position + new Vector2(-l.cote * 380f, 0f);
                        Gerbe(1, origine, ROSE, 16, 700f, 44f);
                        Gerbe(2, origine, l.cote == 0f ? OR : CYAN, 22, 900f, 46f);
                        Gerbe(0, origine, Color.white, 26, 1100f, 14f);
                        Eclair(new Vector2(l.cote == 0f ? -demiL : l.cote * -demiL, l.position.y + 60f),
                               new Vector2(l.cote == 0f ? demiL : 0f, l.position.y - 30f), l.cote == 0f ? OR : CYAN);
                        Alpha(_flash, 0.28f);
                        Son(_sonFoudre, 0.45f, l.cote == 0f ? 0.7f : 1.2f);
                        Son(_sonCarillon, 0.35f, l.cote == 0f ? 0.75f : 1.25f);
                    }
                }
            }

            // --- Pluie continue de cœurs et d'étoiles une fois les noms affichés ------
            if (_t > 3.4f && _t >= _prochaineGerbe)
            {
                _prochaineGerbe = _t + 0.05f;
                float x = Random.Range(-demiL, demiL);
                int forme = Random.value < 0.5f ? 1 : 2;
                Emettre(forme, new Vector2(x, -demiH - 30f), new Vector2(Random.Range(-60f, 60f), Random.Range(320f, 620f)),
                        forme == 1 ? Color.Lerp(ROSE, Color.white, Random.value * 0.4f)
                                   : Color.Lerp(Random.value < 0.5f ? CYAN : OR, Color.white, Random.value * 0.4f),
                        Random.Range(20f, 52f), Random.Range(2.2f, 3.6f), -40f);
            }
            if (_t > 6.2f && _t >= _prochainEclair)
            {
                _prochainEclair = _t + Random.Range(0.35f, 0.8f);
                Vector2 a = new Vector2(Random.Range(-demiL, demiL), demiH);
                Vector2 b = new Vector2(Random.Range(-demiL * 0.7f, demiL * 0.7f), Random.Range(-demiH, 0f));
                Eclair(a, b, Random.value < 0.5f ? VIOLET : CYAN);
                Gerbe(0, b, Color.white, 14, 600f, 12f);
                Alpha(_flash, 0.16f);
                Son(_sonFoudre, 0.25f, Random.Range(0.9f, 1.5f));
            }

            // --- Particules ------------------------------------------------------------
            for (int i = 0; i < _grains.Count; i++)
            {
                Grain g = _grains[i];
                if (g.vie <= 0f) continue;
                g.vie -= dt;
                if (g.vie <= 0f)
                {
                    g.image.gameObject.SetActive(false);
                    continue;
                }
                g.v.y -= g.gravite * dt;
                g.v *= 1f - dt * 0.9f;
                g.p += g.v * dt;
                g.rotation += g.vr * dt;
                float f = g.vie / g.duree;
                g.rt.anchoredPosition = g.p;
                g.rt.sizeDelta = Vector2.one * g.taille * (0.5f + 0.5f * Mathf.Sin(f * Mathf.PI));
                g.rt.localRotation = Quaternion.Euler(0f, 0f, g.rotation);
                Color c = g.couleur;
                c.a = Mathf.Clamp01(f * 2.5f);
                g.image.color = c;
            }
            for (int i = 0; i < _eclairs.Count; i++)
            {
                if (_eclairsVie[i] <= 0f) continue;
                _eclairsVie[i] -= dt;
                if (_eclairsVie[i] <= 0f) _eclairs[i].gameObject.SetActive(false);
                else Alpha(_eclairs[i], _eclairsVie[i] / 0.16f);
            }
        }
    }
}
