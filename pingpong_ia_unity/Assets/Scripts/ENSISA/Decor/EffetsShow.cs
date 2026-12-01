using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PingPongIA
{
    /// <summary>
    /// Les grands effets spéciaux des « shows » : quand on choisit un
    /// personnage, et quand il gagne le match. Tout est généré par le code.
    ///
    /// Chaque show commence par une « virtualisation » (des anneaux de
    /// lumière montent le long du personnage, des filets de données
    /// s'élèvent du sol), puis vient la signature du personnage :
    ///   Mina    — éclairs de cœurs, cœur géant qui éclate ;
    ///   Mamadou — colonne de feu doré, ondes de choc au sol ;
    ///   Becker  — orage : la foudre tombe tout autour de lui ;
    ///   Sofia   — couronne d'étoiles en spirale ;
    ///   Léa     — éclairs en zigzag et traits de vitesse ;
    ///   Léo     — virtualisation complète, mur d'anneaux.
    /// À la victoire s'ajoute un feu d'artifice au-dessus de la table.
    /// </summary>
    public class EffetsShow : MonoBehaviour
    {
        private ParticleSystem _coeurs, _etoiles, _points, _anneaux, _filets;
        private readonly List<LineRenderer> _eclairs = new List<LineRenderer>();
        private readonly List<float> _vieEclairs = new List<float>();
        private readonly List<Vector3> _departEclairs = new List<Vector3>();
        private readonly List<Vector3> _arriveeEclairs = new List<Vector3>();
        private readonly List<float> _refaireEclairs = new List<float>();
        private Material _matTrait;
        private Light _lumiere;
        private float _eclat;
        private LecteurSons _audio;
        private AudioClip _sonFoudre, _sonMagie, _sonMontee, _sonFeu;

        private void Awake()
        {
            _coeurs = Systeme("Coeurs", FabriqueMateriau.TextureCoeur(), ParticleSystemRenderMode.Billboard, 0.25f);
            _etoiles = Systeme("Etoiles", FabriqueMateriau.TextureEtoile(), ParticleSystemRenderMode.Billboard, 0.1f);
            _points = Systeme("Points", FabriqueMateriau.TexturePoint(), ParticleSystemRenderMode.Billboard, 0.9f);
            _anneaux = Systeme("Anneaux", FabriqueMateriau.TextureAnneau(), ParticleSystemRenderMode.HorizontalBillboard, 0f);
            _filets = Systeme("Filets", FabriqueMateriau.TextureTrait(), ParticleSystemRenderMode.Stretch, 0f);
            ParticleSystemRenderer rf = _filets.GetComponent<ParticleSystemRenderer>();
            rf.lengthScale = 7f;
            rf.velocityScale = 0.12f;

            _matTrait = FabriqueMateriau.CreerAdditif(FabriqueMateriau.TextureTrait());

            GameObject go = new GameObject("LumiereShow");
            go.transform.SetParent(transform, false);
            _lumiere = go.AddComponent<Light>();
            _lumiere.type = LightType.Point;
            _lumiere.range = 4f;
            _lumiere.intensity = 0f;
            _lumiere.shadows = LightShadows.None;

            _audio = gameObject.AddComponent<LecteurSons>();
            _audio.ignorerVolumeEcoute = true;
            _audio.volumeGeneral = 0.8f;
            _sonFoudre = Synthe.Foudre();
            _sonMagie = Synthe.Carillon(new[] { 784f, 988f, 1175f, 1568f, 1976f, 2349f }, 0.07f);
            _sonMontee = Synthe.Montee(1.1f, 180f, 1400f);
            _sonFeu = Synthe.Explosion(0.9f);
        }

        private ParticleSystem Systeme(string nom, Texture2D forme, ParticleSystemRenderMode mode, float gravite)
        {
            GameObject go = new GameObject(nom);
            go.transform.SetParent(transform, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 3000;
            main.gravityModifier = gravite;
            main.useUnscaledTime = true;      // les shows ne ralentissent pas avec le jeu
            main.startLifetime = 1f;
            main.startSpeed = 0f;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule forme2 = ps.shape;
            forme2.enabled = false;

            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f),
                        new GradientAlphaKey(0.85f, 0.6f), new GradientAlphaKey(0f, 1f) });
            ParticleSystem.ColorOverLifetimeModule couleur = ps.colorOverLifetime;
            couleur.enabled = true;
            couleur.color = new ParticleSystem.MinMaxGradient(g);

            ParticleSystemRenderer rendu = ps.GetComponent<ParticleSystemRenderer>();
            rendu.renderMode = mode;
            rendu.material = FabriqueMateriau.CreerAdditif(forme);
            rendu.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        // ------------------------------------------------------------------
        // Briques de base
        // ------------------------------------------------------------------

        private static void Grain(ParticleSystem ps, Vector3 position, Vector3 vitesse, Color couleur,
                                  float taille, float duree, float rotation = 0f)
        {
            ParticleSystem.EmitParams e = new ParticleSystem.EmitParams();
            e.position = position;
            e.velocity = vitesse;
            e.startColor = couleur;
            e.startSize = taille;
            e.startLifetime = duree;
            e.rotation = rotation;
            ps.Emit(e, 1);
        }

        /// <summary>
        /// Les shows étaient trop aveuglants (bloom, éclairs, éclats de
        /// lumière) : toutes les intensités passent par ce facteur.
        /// </summary>
        private const float DOUCEUR = 0.45f;

        private static Color Vif(Color c, float force)
        {
            float f = Mathf.Max(0.8f, force * DOUCEUR);
            return new Color(c.r * f, c.g * f, c.b * f, 1f);
        }

        /// <summary>Un éclair entre deux points ; il se redessine sans cesse pendant sa courte vie.</summary>
        private void Eclair(Vector3 depart, Vector3 arrivee, Color couleur, float largeur, float duree)
        {
            LineRenderer l = null;
            int index = -1;
            for (int i = 0; i < _eclairs.Count; i++)
            {
                if (_vieEclairs[i] <= 0f) { l = _eclairs[i]; index = i; break; }
            }
            if (l == null)
            {
                if (_eclairs.Count >= 40) return;
                GameObject go = new GameObject("Eclair");
                go.transform.SetParent(transform, false);
                l = go.AddComponent<LineRenderer>();
                l.material = _matTrait;
                l.useWorldSpace = true;
                l.textureMode = LineTextureMode.Stretch;
                l.shadowCastingMode = ShadowCastingMode.Off;
                l.numCornerVertices = 2;
                l.alignment = LineAlignment.View;
                _eclairs.Add(l);
                _vieEclairs.Add(0f);
                _departEclairs.Add(Vector3.zero);
                _arriveeEclairs.Add(Vector3.zero);
                _refaireEclairs.Add(0f);
                index = _eclairs.Count - 1;
            }
            l.enabled = true;
            l.startWidth = largeur * 0.6f;
            l.endWidth = largeur * 0.3f;
            Color c = Vif(Color.Lerp(couleur, Color.white, 0.25f), 2.4f);
            l.startColor = c;
            l.endColor = c;
            _vieEclairs[index] = duree;
            _departEclairs[index] = depart;
            _arriveeEclairs[index] = arrivee;
            _refaireEclairs[index] = 0f;
        }

        private static void Zigzag(LineRenderer l, Vector3 a, Vector3 b)
        {
            const int n = 14;
            l.positionCount = n;
            float amplitude = (b - a).magnitude * 0.11f;
            for (int i = 0; i < n; i++)
            {
                float f = i / (float)(n - 1);
                Vector3 p = Vector3.Lerp(a, b, f);
                if (i > 0 && i < n - 1) p += Random.insideUnitSphere * amplitude * Mathf.Sin(f * Mathf.PI);
                l.SetPosition(i, p);
            }
        }

        private void Eclat(Vector3 position, Color couleur, float force)
        {
            _lumiere.transform.position = position;
            _lumiere.color = Color.Lerp(couleur, Color.white, 0.35f);
            _eclat = Mathf.Max(_eclat, Mathf.Min(force * 0.12f, 1.6f));
        }

        private void Son(AudioClip clip, float volume, float hauteur = 1f)
        {
            if (_audio == null) return;
            // Chaque son a sa propre voix : changer la hauteur d'un son ne
            // déforme plus ceux qui sont encore en train de jouer.
            _audio.Jouer(clip, volume, hauteur, 0.05f);
        }

        /// <summary>Gerbe de particules dans toutes les directions.</summary>
        private void Gerbe(ParticleSystem ps, Vector3 centre, Color couleur, int nombre, float vitesse,
                           float taille, float duree)
        {
            for (int i = 0; i < nombre; i++)
            {
                Vector3 v = Random.onUnitSphere * vitesse * Random.Range(0.35f, 1f);
                Color c = Vif(Color.Lerp(couleur, Color.white, Random.Range(0f, 0.25f)), 2.2f);
                Grain(ps, centre, v, c, taille * Random.Range(0.5f, 1.2f), duree * Random.Range(0.6f, 1f),
                      Random.Range(-0.4f, 0.4f));
            }
        }

        /// <summary>Virtualisation : des anneaux montent le long du corps, des filets de données s'élèvent.</summary>
        private IEnumerator Virtualisation(Vector3 pied, Color couleur, float duree, float rayon)
        {
            Son(_sonMontee, 0.5f);
            float t = 0f;
            float prochain = 0f;
            while (t < duree)
            {
                if (t >= prochain)
                {
                    prochain += 0.2f;
                    Grain(_anneaux, pied + Vector3.up * 0.05f, Vector3.up * 1.55f, Vif(couleur, 1.6f),
                          rayon * 2f * Random.Range(0.9f, 1.15f), 1.25f);
                    for (int i = 0; i < 2; i++)
                    {
                        float a = Random.value * Mathf.PI * 2f;
                        Vector3 p = pied + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * rayon * Random.Range(0.6f, 1.5f);
                        Grain(_filets, p, Vector3.up * Random.Range(2.2f, 4.2f),
                              Vif(Color.Lerp(couleur, Color.white, 0.4f), 2f), 0.035f, Random.Range(0.4f, 0.8f));
                    }
                }
                Eclat(pied + Vector3.up * 1.6f, couleur, 3f);
                t += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        // ------------------------------------------------------------------
        // Les shows
        // ------------------------------------------------------------------

        /// <summary>Lance le show d'un personnage, à ses pieds. <paramref name="final"/> : version victoire.</summary>
        public void Lancer(int personnage, Vector3 pied, Color couleur, bool final)
        {
            StartCoroutine(Show(personnage, pied, couleur, final));
            if (final) StartCoroutine(FeuArtifice(couleur, 5f));
        }

        private IEnumerator Show(int personnage, Vector3 pied, Color couleur, bool final)
        {
            Vector3 buste = pied + Vector3.up * 1.2f;
            Camera cam = Camera.main;
            Vector3 versCamera = cam != null ? (cam.transform.position - buste).normalized : Vector3.back;

            yield return Virtualisation(pied, couleur, 0.7f, 0.55f);
            float duree = final ? 4f : 2.4f;

            switch (personnage)
            {
                case 0: yield return ShowCoeurs(pied, buste, versCamera, duree); break;
                case 1: yield return ShowFeu(pied, duree); break;
                case 2: yield return ShowOrage(pied, couleur, duree); break;
                case 3: yield return ShowEtoiles(pied, duree); break;
                case 4: yield return ShowZigzag(pied, buste, duree); break;
                default: yield return ShowVirtuel(pied, couleur, duree); break;
            }
        }

        /// <summary>Mina : des éclairs faits de cœurs filent vers le public, puis un cœur géant éclate.</summary>
        private IEnumerator ShowCoeurs(Vector3 pied, Vector3 buste, Vector3 versCamera, float duree)
        {
            Color rose = new Color(1f, 0.25f, 0.55f);
            Color rouge = new Color(1f, 0.1f, 0.2f);
            Son(_sonMagie, 0.55f);
            float t = 0f, prochainEclair = 0f, prochaineFontaine = 0f;
            Vector3 droite = Vector3.Cross(Vector3.up, versCamera).normalized;
            while (t < duree)
            {
                if (t >= prochainEclair)
                {
                    prochainEclair += 0.55f;
                    // Un éclair de cœurs : une ligne brisée, un cœur à chaque sommet.
                    Vector3 fin = buste + versCamera * Random.Range(1.6f, 2.6f) + droite * Random.Range(-1.6f, 1.6f) +
                                  Vector3.up * Random.Range(-0.3f, 1.3f);
                    const int n = 10;
                    for (int i = 1; i <= n; i++)
                    {
                        float f = i / (float)n;
                        Vector3 p = Vector3.Lerp(buste, fin, f) + Random.insideUnitSphere * 0.16f * Mathf.Sin(f * Mathf.PI);
                        Grain(_coeurs, p, Random.insideUnitSphere * 0.25f + Vector3.up * 0.35f,
                              Vif(Color.Lerp(rose, rouge, Random.value), 2.4f), Random.Range(0.07f, 0.16f),
                              Random.Range(0.7f, 1.3f), Random.Range(-0.35f, 0.35f));
                    }
                    Grain(_coeurs, fin, Vector3.up * 0.2f, Vif(rose, 3f), 0.34f, 0.9f);
                    Eclat(buste, rose, 9f);
                    Son(_sonMagie, 0.25f, Random.Range(1.1f, 1.5f));
                }
                if (t >= prochaineFontaine)
                {
                    prochaineFontaine += 0.07f;
                    // Fontaine de petits cœurs en spirale autour d'elle.
                    float a = t * 7f;
                    Vector3 p = pied + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.55f + Vector3.up * 0.2f;
                    Grain(_coeurs, p, Vector3.up * Random.Range(1.2f, 2.2f) + Random.insideUnitSphere * 0.3f,
                          Vif(Color.Lerp(rose, Color.white, Random.value * 0.5f), 2f), Random.Range(0.05f, 0.11f),
                          Random.Range(1.0f, 1.6f), Random.Range(-0.5f, 0.5f));
                }
                t += Time.unscaledDeltaTime;
                yield return null;
            }

            // Final : un grand cœur dessiné en cœurs, qui gonfle et éclate.
            Vector3 centre = buste + Vector3.up * 0.75f;
            for (int i = 0; i < 70; i++)
            {
                float a = i / 70f * Mathf.PI * 2f;
                float x = 16f * Mathf.Pow(Mathf.Sin(a), 3f);
                float y = 13f * Mathf.Cos(a) - 5f * Mathf.Cos(2f * a) - 2f * Mathf.Cos(3f * a) - Mathf.Cos(4f * a);
                Vector3 dir = (droite * x + Vector3.up * y) / 16f;
                Grain(_coeurs, centre + dir * 0.25f, dir * 1.5f, Vif(Color.Lerp(rose, rouge, 0.4f), 3f), 0.15f, 1.5f);
            }
            Gerbe(_etoiles, centre, rose, 20, 2.4f, 0.12f, 1.0f);
            Eclat(centre, rose, 22f);
            Son(_sonFeu, 0.5f, 1.5f);
        }

        /// <summary>Mamadou : une colonne de feu doré monte du sol, des ondes de choc partent de ses pieds.</summary>
        private IEnumerator ShowFeu(Vector3 pied, float duree)
        {
            Color or = new Color(1f, 0.72f, 0.15f);
            Color braise = new Color(1f, 0.3f, 0.05f);
            Son(_sonFeu, 0.7f, 0.7f);
            float t = 0f, prochaineOnde = 0f;
            while (t < duree)
            {
                for (int i = 0; i < 3; i++)
                {
                    float a = Random.value * Mathf.PI * 2f;
                    float r = Random.Range(0.25f, 0.7f);
                    Vector3 p = pied + new Vector3(Mathf.Cos(a) * r, 0.05f, Mathf.Sin(a) * r);
                    Vector3 v = Vector3.up * Random.Range(2.2f, 4.6f) + new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * 1.3f;
                    Grain(_points, p, v, Vif(Color.Lerp(braise, or, Random.value), 2.6f),
                          Random.Range(0.05f, 0.14f), Random.Range(0.5f, 1.0f));
                }
                if (t >= prochaineOnde)
                {
                    prochaineOnde += 0.8f;
                    StartCoroutine(Onde(pied, or, 3.5f, 0.7f));
                    Eclat(pied + Vector3.up, or, 10f);
                }
                Eclat(pied + Vector3.up, or, 7f);
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            Gerbe(_points, pied + Vector3.up * 1.3f, or, 50, 3.5f, 0.09f, 1.1f);
            Gerbe(_etoiles, pied + Vector3.up * 1.3f, or, 12, 2.4f, 0.15f, 1.0f);
        }

        /// <summary>Une onde de choc : un anneau au sol qui s'élargit.</summary>
        private IEnumerator Onde(Vector3 centre, Color couleur, float rayon, float duree)
        {
            float t = 0f;
            float prochain = 0f;
            while (t < duree)
            {
                if (t >= prochain)
                {
                    prochain += 0.03f;
                    float f = t / duree;
                    Color c = Vif(couleur, 2.4f * (1f - f));
                    Grain(_anneaux, centre + Vector3.up * 0.03f, Vector3.zero, c, Mathf.Lerp(0.5f, rayon, f), 0.09f);
                }
                t += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        /// <summary>Becker : l'orage. La foudre tombe tout autour de lui, puis sur lui.</summary>
        private IEnumerator ShowOrage(Vector3 pied, Color couleur, float duree)
        {
            Color bleu = new Color(0.35f, 0.7f, 1f);
            float t = 0f, prochain = 0f;
            while (t < duree)
            {
                if (t >= prochain)
                {
                    prochain += Random.Range(0.5f, 0.85f);
                    float a = Random.value * Mathf.PI * 2f;
                    float r = Random.Range(0.6f, 1.9f);
                    Vector3 sol = pied + new Vector3(Mathf.Cos(a) * r, 0.02f, Mathf.Sin(a) * r);
                    Vector3 ciel = sol + new Vector3(Random.Range(-0.7f, 0.7f), 5.2f, Random.Range(-0.7f, 0.7f));
                    Eclair(ciel, sol, bleu, 0.06f, 0.15f);
                    Gerbe(_points, sol, bleu, 10, 1.8f, 0.05f, 0.45f);
                    StartCoroutine(Onde(sol, bleu, 1.1f, 0.3f));
                    Eclat(sol + Vector3.up * 0.6f, bleu, 10f);
                    Son(_sonFoudre, 0.35f, Random.Range(0.85f, 1.25f));
                }
                // Arcs électriques qui courent sur lui.
                if (Random.value < 0.04f)
                {
                    Vector3 p = pied + Vector3.up * Random.Range(0.4f, 1.7f);
                    Eclair(p + Random.insideUnitSphere * 0.4f, p + Random.insideUnitSphere * 0.4f, Color.white, 0.02f, 0.1f);
                }
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            // Coup de canon final : la foudre tombe droit sur lui.
            Eclair(pied + new Vector3(Random.Range(-0.3f, 0.3f), 6f, Random.Range(-0.3f, 0.3f)),
                   pied + Vector3.up * 0.05f, bleu, 0.1f, 0.3f);
            Gerbe(_points, pied + Vector3.up * 1f, bleu, 60, 3.5f, 0.08f, 0.9f);
            StartCoroutine(Onde(pied, bleu, 4f, 0.6f));
            Eclat(pied + Vector3.up, bleu, 14f);
            Son(_sonFoudre, 0.6f, 0.6f);
        }

        /// <summary>Sofia : une couronne d'étoiles monte en spirale autour d'elle.</summary>
        private IEnumerator ShowEtoiles(Vector3 pied, float duree)
        {
            Color violet = new Color(0.72f, 0.45f, 1f);
            Color givre = new Color(0.6f, 0.9f, 1f);
            Son(_sonMagie, 0.6f, 0.8f);
            float t = 0f, prochain = 0f;
            while (t < duree)
            {
                if (t >= prochain)
                {
                    prochain += 0.05f;
                    for (int k = 0; k < 3; k++)
                    {
                        float a = t * 5.5f + k * Mathf.PI * 2f / 3f;
                        float h = Mathf.Repeat(t * 0.9f + k * 0.33f, 1f) * 2.1f;
                        float r = 0.75f - h * 0.12f;
                        Vector3 p = pied + new Vector3(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r);
                        Grain(_etoiles, p, Random.insideUnitSphere * 0.12f,
                              Vif(Color.Lerp(violet, givre, Random.value), 2.6f), Random.Range(0.08f, 0.2f),
                              Random.Range(0.5f, 1.0f), Random.Range(0f, 1.5f));
                    }
                }
                if (Random.value < 0.06f) Son(_sonMagie, 0.2f, Random.Range(1.2f, 1.7f));
                Eclat(pied + Vector3.up * 1.2f, violet, 8f);
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            // La couronne éclate en pluie d'étoiles.
            Vector3 tete = pied + Vector3.up * 2.0f;
            for (int i = 0; i < 28; i++)
            {
                float a = i / 28f * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0.35f, Mathf.Sin(a));
                Grain(_etoiles, tete, dir * 2.6f, Vif(Color.Lerp(violet, Color.white, 0.4f), 3f), 0.24f, 1.4f, a);
            }
            Eclat(tete, violet, 22f);
        }

        /// <summary>Léa : des éclairs en zigzag partent d'elle dans tous les sens, avec des traits de vitesse.</summary>
        private IEnumerator ShowZigzag(Vector3 pied, Vector3 buste, float duree)
        {
            Color jaune = new Color(1f, 0.92f, 0.25f);
            float t = 0f, prochain = 0f;
            while (t < duree)
            {
                if (t >= prochain)
                {
                    prochain += 0.3f;
                    Vector3 dir = Random.onUnitSphere;
                    dir.y = Mathf.Abs(dir.y) * 0.7f;
                    Vector3 fin = buste + dir.normalized * Random.Range(1.2f, 2.8f);
                    Eclair(buste + Random.insideUnitSphere * 0.25f, fin, jaune, 0.035f, 0.12f);
                    Gerbe(_points, fin, jaune, 5, 1.2f, 0.04f, 0.35f);
                    for (int i = 0; i < 2; i++)
                    {
                        Vector3 p = pied + new Vector3(Random.Range(-1.4f, 1.4f), Random.Range(0.2f, 2f), Random.Range(-1f, 1f));
                        Grain(_filets, p, new Vector3(Random.value < 0.5f ? -9f : 9f, 0f, 0f), Vif(jaune, 2f), 0.03f, 0.22f);
                    }
                    Eclat(buste + Vector3.up * 0.6f, jaune, 6f);
                    if (Random.value < 0.3f) Son(_sonFoudre, 0.22f, Random.Range(1.3f, 1.8f));
                }
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            Gerbe(_etoiles, buste, jaune, 18, 2.6f, 0.14f, 0.9f);
            StartCoroutine(Onde(pied, jaune, 3.5f, 0.5f));
        }

        /// <summary>Léo : virtualisation complète, un mur d'anneaux et une grille de données.</summary>
        private IEnumerator ShowVirtuel(Vector3 pied, Color couleur, float duree)
        {
            Color cyan = new Color(0.2f, 0.95f, 1f);
            StartCoroutine(Virtualisation(pied, cyan, duree, 0.85f));
            float t = 0f, prochain = 0f;
            while (t < duree)
            {
                if (t >= prochain)
                {
                    prochain += 0.65f;
                    StartCoroutine(Onde(pied, cyan, 2.8f, 0.55f));
                    Gerbe(_points, pied + Vector3.up * Random.Range(0.4f, 1.8f), cyan, 10, 1.2f, 0.04f, 0.6f);
                }
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            Gerbe(_points, pied + Vector3.up * 1.2f, cyan, 55, 3.2f, 0.06f, 1f);
            Eclat(pied + Vector3.up, cyan, 12f);
        }

        /// <summary>Feu d'artifice au-dessus de la table, aux couleurs du vainqueur.</summary>
        private IEnumerator FeuArtifice(Color couleur, float duree)
        {
            Color[] palette =
            {
                couleur, Color.white, new Color(1f, 0.82f, 0.2f), new Color(1f, 0.3f, 0.6f), new Color(0.3f, 0.9f, 1f)
            };
            float t = 0f, prochain = 0.4f;
            while (t < duree)
            {
                if (t >= prochain)
                {
                    prochain += Random.Range(0.7f, 1.1f);
                    Vector3 centre = new Vector3(Random.Range(-2.6f, 2.6f), Random.Range(2.3f, 3.6f), Random.Range(-0.4f, 1.6f));
                    Color c = palette[Random.Range(0, palette.Length)];
                    Gerbe(_points, centre, c, 45, 2.8f, 0.06f, 1.4f);
                    Gerbe(_etoiles, centre, Color.Lerp(c, Color.white, 0.3f), 5, 1.4f, 0.13f, 1.0f);
                    // Une gerbe sur trois seulement fait du bruit, en petit « pop » léger :
                    // avant, une explosion grave toutes les 0,2 à 0,5 s faisait un
                    // grondement continu qui couvrait la voix et le public.
                    if (Random.value < 0.35f) Son(_sonFeu, 0.18f, Random.Range(1.5f, 2.0f));
                }
                t += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < _eclairs.Count; i++)
            {
                if (_vieEclairs[i] <= 0f) continue;
                _vieEclairs[i] -= dt;
                _refaireEclairs[i] -= dt;
                if (_vieEclairs[i] <= 0f)
                {
                    _eclairs[i].enabled = false;
                    continue;
                }
                if (_refaireEclairs[i] <= 0f)
                {
                    _refaireEclairs[i] = 0.045f;
                    Zigzag(_eclairs[i], _departEclairs[i], _arriveeEclairs[i]);
                }
            }
            _eclat = Mathf.MoveTowards(_eclat, 0f, dt * 12f);
            _lumiere.intensity = _eclat;
        }
    }
}
