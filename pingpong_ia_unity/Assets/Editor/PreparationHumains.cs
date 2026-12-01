using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace PingPongIA.EditorTools
{
    /// <summary>
    /// Prépare les humains du jeu à partir des modèles de la bibliothèque
    /// Microsoft Rocketbox (licence MIT, dossier Assets/Humains) :
    ///   - règle l'import des modèles (squelette humanoïde) et des animations ;
    ///   - crée les matériaux, le contrôleur d'animation ;
    ///   - fabrique un prefab par joueur (maillage détaillé, animé) ;
    ///   - fige quelques poses en maillages légers pour les supporters.
    /// Tout est écrit dans Assets/Resources/Humains, chargé par le jeu.
    /// </summary>
    public static class PreparationHumains
    {
        private const string SRC = "Assets/Humains";
        private const string DST = "Assets/Resources/Humains";

        private static readonly string[] Joueurs =
        {
            "Female_Party_02", "Male_Adult_04", "Male_Adult_12",
            "Female_Adult_17", "Female_Adult_12", "Sports_Male_04"
        };

        private static readonly string[] Supporters =
        {
            "Female_Adult_01", "Female_Adult_03", "Female_Adult_08", "Male_Adult_01",
            "Male_Adult_06", "Male_Adult_10", "Male_Adult_17", "Sports_Male_03"
        };

        // État du contrôleur -> fichier d'animation.
        private static readonly string[,] Etats =
        {
            { "Attente", "m_idle_neutral_01" }, { "Joie1", "m_cheer_03" }, { "Joie2", "m_cheer_04" },
            { "Joie3", "m_cheer_05" }, { "Peine", "m_gestic_listen_sad_01" }, { "Danse", "m_dancing_cool" },
            { "Danse2", "m_dancing_silly" }, { "Salut", "m_wave_01" }, { "Applaudir", "m_claphands_01" },
            { "Assis", "m_sit_chair_breathe_01" }, { "Respire", "m_idle_breathe_01" }
        };

        // Poses figées des supporters : état, instant (0..1).
        private static readonly string[] PosesEtat = { "Assis", "Joie1", "Joie1", "Joie2" };
        private static readonly float[] PosesTemps = { 0.1f, 0.35f, 0.6f, 0.45f };

        public static void Preparer()
        {
            if (!AssetDatabase.IsValidFolder(SRC)) { Debug.LogWarning("HUMAINS absents : " + SRC); return; }

            AssetDatabase.DeleteAsset(DST);
            Directory.CreateDirectory(DST);
            AssetDatabase.Refresh();

            ReglerTextures();
            Avatar reference = ReglerModeles();
            ReglerAnimations(reference);
            AnimatorController controleur = CreerControleur();

            foreach (string modele in Joueurs) CreerJoueur(modele, controleur);
            for (int i = 0; i < Supporters.Length; i++) CreerSupporter(i, Supporters[i], controleur);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("HUMAINS_OK");
        }

        // ------------------------------------------------------------------
        // Import
        // ------------------------------------------------------------------

        private static void ReglerTextures()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { SRC + "/Textures" }))
            {
                string chemin = AssetDatabase.GUIDToAssetPath(guid);
                TextureImporter ti = (TextureImporter)AssetImporter.GetAtPath(chemin);
                bool normale = chemin.Contains("_normal");
                TextureImporterType type = normale ? TextureImporterType.NormalMap : TextureImporterType.Default;
                // Compression haute qualité (BC7) : la compression normale (DXT1)
                // faisait des blocs visibles sur les visages et les tenues.
                if (ti.textureType == type && ti.mipmapEnabled && ti.anisoLevel == 8 &&
                    ti.textureCompression == TextureImporterCompression.CompressedHQ) continue;
                ti.textureType = type;
                ti.mipmapEnabled = true;
                ti.anisoLevel = 8;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.compressionQuality = 100;
                ti.alphaIsTransparency = chemin.Contains("_opacity");
                ti.SaveAndReimport();
            }
        }

        private static Avatar AvatarDe(string chemin)
        {
            return AssetDatabase.LoadAllAssetsAtPath(chemin).OfType<Avatar>().FirstOrDefault();
        }

        private static Avatar ReglerModeles()
        {
            Avatar reference = null;
            foreach (string modele in Joueurs.Concat(Supporters))
            {
                string chemin = SRC + "/Modeles/" + modele + ".fbx";
                ModelImporter mi = (ModelImporter)AssetImporter.GetAtPath(chemin);
                if (mi == null) { Debug.LogWarning("HUMAINS modele absent " + chemin); continue; }
                if (mi.animationType != ModelImporterAnimationType.Human || mi.importAnimation)
                {
                    mi.animationType = ModelImporterAnimationType.Human;
                    mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                    mi.importAnimation = false;
                    mi.isReadable = true;
                    mi.SaveAndReimport();
                }
                Avatar a = AvatarDe(chemin);
                Debug.Log("HUMAINS avatar " + modele + " valide=" + (a != null && a.isValid) +
                          " humain=" + (a != null && a.isHuman));
                if (modele == "Sports_Male_04") reference = a;
            }
            return reference;
        }

        private static AnimationClip ClipDe(string fichier)
        {
            return AssetDatabase.LoadAllAssetsAtPath(SRC + "/Animations/" + fichier + ".fbx")
                .OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        }

        private static void ReglerAnimations(Avatar reference)
        {
            for (int i = 0; i < Etats.GetLength(0); i++)
            {
                string fichier = Etats[i, 1];
                string chemin = SRC + "/Animations/" + fichier + ".fbx";
                ModelImporter mi = (ModelImporter)AssetImporter.GetAtPath(chemin);
                if (mi == null) { Debug.LogWarning("HUMAINS animation absente " + chemin); continue; }

                if (mi.animationType != ModelImporterAnimationType.Human || mi.clipAnimations.Length == 0)
                {
                    Importer(mi, reference, fichier);
                    AnimationClip essai = ClipDe(fichier);
                    if (essai == null || !essai.isHumanMotion)
                    {
                        // La copie de l'avatar a échoué : on le recrée depuis le fichier d'animation.
                        Debug.Log("HUMAINS repli avatar propre pour " + fichier);
                        Importer(mi, null, fichier);
                    }
                }
                AnimationClip clip = ClipDe(fichier);
                Debug.Log("HUMAINS clip " + fichier + " ok=" + (clip != null) +
                          (clip != null ? " humain=" + clip.isHumanMotion + " duree=" + clip.length : ""));
            }
        }

        private static void Importer(ModelImporter mi, Avatar reference, string nom)
        {
            mi.animationType = ModelImporterAnimationType.Human;
            if (reference != null)
            {
                mi.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                mi.sourceAvatar = reference;
            }
            else
            {
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mi.sourceAvatar = null;
            }
            mi.importAnimation = true;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.SaveAndReimport();

            ModelImporterClipAnimation[] clips = mi.defaultClipAnimations;
            foreach (ModelImporterClipAnimation c in clips)
            {
                c.name = nom;
                c.loopTime = true;
                c.lockRootRotation = true;
                c.lockRootHeightY = true;
                c.lockRootPositionXZ = true;
                c.keepOriginalOrientation = true;
                c.keepOriginalPositionY = true;
                c.keepOriginalPositionXZ = true;
            }
            mi.clipAnimations = clips;
            mi.SaveAndReimport();
        }

        // ------------------------------------------------------------------
        // Contrôleur d'animation
        // ------------------------------------------------------------------

        private static AnimatorController CreerControleur()
        {
            AnimatorController c = AnimatorController.CreateAnimatorControllerAtPath(DST + "/Controleur.controller");
            AnimatorStateMachine machine = c.layers[0].stateMachine;
            for (int i = 0; i < Etats.GetLength(0); i++)
            {
                AnimatorState etat = machine.AddState(Etats[i, 0]);
                etat.motion = ClipDe(Etats[i, 1]);
                if (i == 0) machine.defaultState = etat;
            }
            // La passe de cinématique inverse sert à poser la main sur la raquette.
            AnimatorControllerLayer[] couches = c.layers;
            couches[0].iKPass = true;
            c.layers = couches;
            EditorUtility.SetDirty(c);
            return c;
        }

        // ------------------------------------------------------------------
        // Matériaux
        // ------------------------------------------------------------------

        private static Texture2D Texture(string nom)
        {
            foreach (string ext in new[] { ".jpg", ".png" })
            {
                Texture2D t = AssetDatabase.LoadAssetAtPath<Texture2D>(SRC + "/Textures/" + nom + ext);
                if (t != null) return t;
            }
            return null;
        }

        private static Material Materiau(string id, string partie)
        {
            string chemin = DST + "/M_" + id + "_" + partie + ".mat";
            Material existant = AssetDatabase.LoadAssetAtPath<Material>(chemin);
            if (existant != null) return existant;

            Material m = new Material(Shader.Find(FabriqueMateriau.SHADER_LIT));
            m.SetColor("_BaseColor", Color.white);
            m.SetTexture("_BaseMap", Texture(id + "_" + partie + "_color"));
            m.SetFloat("_Smoothness", 0.22f);
            m.SetFloat("_Metallic", 0f);
            Texture2D normale = Texture(id + "_" + partie + "_normal");
            if (normale != null)
            {
                m.SetTexture("_BumpMap", normale);
                m.EnableKeyword("_NORMALMAP");
            }
            if (partie == "opacity")
            {
                // Cheveux et cils : découpe par l'alpha, visibles des deux côtés.
                m.SetFloat("_AlphaClip", 1f);
                m.SetFloat("_Cutoff", 0.35f);
                m.SetFloat("_Cull", 0f);
                m.EnableKeyword("_ALPHATEST_ON");
                m.renderQueue = 2450;
                m.SetOverrideTag("RenderType", "TransparentCutout");
            }
            AssetDatabase.CreateAsset(m, chemin);
            return m;
        }

        private static Material[] Habiller(Renderer r, string id)
        {
            Material[] origine = r.sharedMaterials;
            Material[] resultat = new Material[origine.Length];
            for (int i = 0; i < origine.Length; i++)
            {
                string nom = origine[i] != null ? origine[i].name.ToLower() : "";
                string partie = nom.Contains("opacity") ? "opacity"
                              : nom.Contains("head") ? "head"
                              : nom.Contains("body") ? "body"
                              : (i == 0 ? "body" : "head");
                Debug.Log("HUMAINS materiau " + r.name + " [" + i + "] " + nom + " -> " + partie);
                resultat[i] = Materiau(id, partie);
            }
            return resultat;
        }

        // ------------------------------------------------------------------
        // Prefabs
        // ------------------------------------------------------------------

        /// <summary>Instancie un modèle en ne gardant que le niveau de détail voulu.</summary>
        private static GameObject Instancier(string modele, string niveau, out string id)
        {
            id = "";
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(SRC + "/Modeles/" + modele + ".fbx");
            if (source == null) return null;
            GameObject inst = Object.Instantiate(source);
            inst.name = modele;
            inst.transform.position = Vector3.zero;
            inst.transform.rotation = Quaternion.identity;

            // Les niveaux de détail peuvent être imbriqués : on met d'abord à
            // l'abri celui qu'on garde, puis on supprime les autres.
            SkinnedMeshRenderer[] tous = inst.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            List<GameObject> aSupprimer = new List<GameObject>();
            foreach (SkinnedMeshRenderer smr in tous)
            {
                Debug.Log("HUMAINS trouve " + modele + " : " + smr.name + " (parent " + smr.transform.parent.name + ")");
                if (smr.name.Contains(niveau))
                {
                    smr.transform.SetParent(inst.transform, true);
                    id = smr.name.Split('_')[0];
                    Debug.Log("HUMAINS maillage " + smr.name + " triangles=" + smr.sharedMesh.triangles.Length / 3);
                }
                else aSupprimer.Add(smr.gameObject);
            }
            foreach (GameObject go in aSupprimer)
            {
                if (go != null) Object.DestroyImmediate(go);
            }
            return inst;
        }

        private static void CreerJoueur(string modele, AnimatorController controleur)
        {
            string id;
            GameObject inst = Instancier(modele, "_hipoly_", out id);
            if (inst == null) return;

            foreach (SkinnedMeshRenderer smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.sharedMaterials = Habiller(smr, id);
                smr.updateWhenOffscreen = true;
                smr.gameObject.SetActive(true);
            }

            Animator a = inst.GetComponent<Animator>();
            if (a == null) a = inst.AddComponent<Animator>();
            a.runtimeAnimatorController = controleur;
            a.applyRootMotion = false;
            a.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            PrefabUtility.SaveAsPrefabAsset(inst, DST + "/Joueur_" + modele + ".prefab");
            Object.DestroyImmediate(inst);
        }

        /// <summary>
        /// Allège un maillage en fusionnant les sommets voisins (regroupement
        /// par cellules). Les supporters sont vus de loin : quelques milliers
        /// de triangles de moins par personne, sans différence visible.
        /// </summary>
        private static Mesh Simplifier(Mesh source, float cellule)
        {
            Vector3[] sommets = source.vertices;
            Vector3[] normales = source.normals;
            Vector2[] uv = source.uv;
            int[] correspondance = new int[sommets.Length];
            var cellules = new Dictionary<long, int>();
            var nSommets = new List<Vector3>();
            var nNormales = new List<Vector3>();
            var nUv = new List<Vector2>();

            for (int v = 0; v < sommets.Length; v++)
            {
                // La clé inclut la zone de texture, pour ne pas souder les coutures.
                long cle = ((long)Mathf.FloorToInt(sommets[v].x / cellule + 512f) & 1023)
                         | (((long)Mathf.FloorToInt(sommets[v].y / cellule + 64f) & 1023) << 10)
                         | (((long)Mathf.FloorToInt(sommets[v].z / cellule + 512f) & 1023) << 20)
                         | (((long)Mathf.FloorToInt(uv[v].x * 6f) & 15) << 30)
                         | (((long)Mathf.FloorToInt(uv[v].y * 6f) & 15) << 34);
                int index;
                if (!cellules.TryGetValue(cle, out index))
                {
                    index = nSommets.Count;
                    cellules[cle] = index;
                    nSommets.Add(sommets[v]);
                    nNormales.Add(normales[v]);
                    nUv.Add(uv[v]);
                }
                else nNormales[index] += normales[v];
                correspondance[v] = index;
            }
            for (int i = 0; i < nNormales.Count; i++) nNormales[i] = nNormales[i].normalized;

            Mesh m = new Mesh();
            m.SetVertices(nSommets);
            m.SetNormals(nNormales);
            m.SetUVs(0, nUv);
            m.subMeshCount = source.subMeshCount;
            for (int sm = 0; sm < source.subMeshCount; sm++)
            {
                int[] t = source.GetTriangles(sm);
                var nt = new List<int>();
                for (int i = 0; i < t.Length; i += 3)
                {
                    int a = correspondance[t[i]], b = correspondance[t[i + 1]], c = correspondance[t[i + 2]];
                    if (a == b || b == c || a == c) continue;
                    nt.Add(a); nt.Add(b); nt.Add(c);
                }
                m.SetTriangles(nt, sm);
            }
            m.RecalculateBounds();
            return m;
        }

        private static void CreerSupporter(int index, string modele, AnimatorController controleur)
        {
            string id;
            GameObject inst = Instancier(modele, "_hipoly_", out id);
            if (inst == null) return;
            SkinnedMeshRenderer smr = inst.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (smr == null) { Object.DestroyImmediate(inst); return; }
            smr.gameObject.SetActive(true);
            Material[] materiaux = Habiller(smr, id);

            Animator a = inst.GetComponent<Animator>();
            a.runtimeAnimatorController = controleur;
            a.applyRootMotion = false;
            a.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // Poses debout : parmi les animations de joie, on garde les trois
            // instants où les bras montent le plus haut.
            var candidats = new List<KeyValuePair<float, KeyValuePair<string, float>>>();
            foreach (string etat in new[] { "Joie1", "Joie2", "Joie3" })
            {
                for (float t = 0.06f; t < 0.95f; t += 0.08f)
                {
                    a.Rebind();
                    a.Play(etat, 0, t);
                    a.Update(0f);
                    a.Update(0.02f);
                    float haut = Mathf.Max(a.GetBoneTransform(HumanBodyBones.LeftHand).position.y,
                                           a.GetBoneTransform(HumanBodyBones.RightHand).position.y)
                               + 0.5f * Mathf.Min(a.GetBoneTransform(HumanBodyBones.LeftHand).position.y,
                                                  a.GetBoneTransform(HumanBodyBones.RightHand).position.y);
                    candidats.Add(new KeyValuePair<float, KeyValuePair<string, float>>(
                        haut, new KeyValuePair<string, float>(etat, t)));
                }
            }
            candidats.Sort((x, y) => y.Key.CompareTo(x.Key));
            string[] etats = { "Assis", null, null, null };
            float[] temps = { 0.1f, 0f, 0f, 0f };
            int choisis = 1;
            foreach (var c in candidats)
            {
                bool proche = false;
                for (int k = 1; k < choisis; k++)
                {
                    if (etats[k] == c.Value.Key && Mathf.Abs(temps[k] - c.Value.Value) < 0.2f) proche = true;
                }
                if (proche) continue;
                etats[choisis] = c.Value.Key;
                temps[choisis] = c.Value.Value;
                if (++choisis == 4) break;
            }

            for (int p = 0; p < etats.Length; p++)
            {
                a.Rebind();
                a.Play(etats[p], 0, temps[p]);
                a.Update(0f);
                a.Update(0.02f);

                Mesh fige = new Mesh();
                smr.BakeMesh(fige, true);
                Matrix4x4 m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                Vector3[] sommets = fige.vertices;
                Vector3[] normales = fige.normals;
                for (int v = 0; v < sommets.Length; v++)
                {
                    sommets[v] = m.MultiplyPoint3x4(sommets[v]);
                    if (v < normales.Length) normales[v] = m.MultiplyVector(normales[v]);
                }
                fige.vertices = sommets;
                fige.normals = normales;
                fige = Simplifier(fige, 0.04f);
                Debug.Log("HUMAINS pose " + modele + " " + p + " bornes=" + fige.bounds +
                          " triangles=" + fige.triangles.Length / 3);

                string nom = "Foule_" + index + "_" + p;
                AssetDatabase.CreateAsset(fige, DST + "/" + nom + ".asset");

                GameObject go = new GameObject(nom);
                go.AddComponent<MeshFilter>().sharedMesh = fige;
                go.AddComponent<MeshRenderer>().sharedMaterials = materiaux;
                PrefabUtility.SaveAsPrefabAsset(go, DST + "/" + nom + ".prefab");
                Object.DestroyImmediate(go);
            }
            Object.DestroyImmediate(inst);
        }
    }
}
