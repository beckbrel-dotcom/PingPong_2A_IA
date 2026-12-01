using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace PingPongIA.EditorTools
{
    /// <summary>
    /// Genere la scene de jeu et le build Linux, en mode batch (sans
    /// aucune intervention de l'utilisateur dans l'editeur).
    ///
    /// Lancement :
    ///   Unity -batchmode -quit -projectPath ... -executeMethod
    ///   PingPongIA.EditorTools.BuildLinux.ConstruireTout
    /// </summary>
    public static class BuildLinux
    {
        /// <summary>Racine du projet courant (deduite, pour pouvoir compiler ailleurs).</summary>
        private static string RacineProjet
        {
            get { return Path.GetFullPath(Path.Combine(Application.dataPath, "..")); }
        }

        private static string CheminScene
        {
            get { return "Assets/Scenes/JeuPingPong.unity"; }
        }

        /// <summary>Cree la scene, puis construit le joueur Linux.</summary>
        public static void ConstruireTout()
        {
            CreerMateriauxRessources();
            PreparationHumains.Preparer();
            CreerScene();
            ConstruireJoueur();
        }

        /// <summary>
        /// Cree les materiaux de base dans Assets/Resources/.
        ///
        /// Pourquoi : dans un build, Shader.Find ne renvoie un shader que
        /// si un asset du projet le reference. Comme le jeu est construit
        /// par le code, ces materiaux servent de "reference" : ils
        /// garantissent que les shaders URP sont bien inclus dans le
        /// build, sans avoir a les inscrire dans les "Always Included
        /// Shaders" (ce qui ferait compiler des milliers de variantes).
        /// </summary>
        public static void CreerMateriauxRessources()
        {
            // Les chemins de l'AssetDatabase doivent etre RELATIFS au
            // dossier du projet ("Assets/..."), sinon CreateAsset echoue.
            const string dossierAssets = "Assets/Resources";

            if (!AssetDatabase.IsValidFolder(dossierAssets))
            {
                Directory.CreateDirectory(RacineProjet + "/" + dossierAssets);
                AssetDatabase.Refresh();
            }

            CreerMateriau(dossierAssets + "/" + FabriqueMateriau.RESOURCE_LIT + ".mat",
                          FabriqueMateriau.SHADER_LIT, false);
            CreerMateriau(dossierAssets + "/" + FabriqueMateriau.RESOURCE_UNLIT + ".mat",
                          FabriqueMateriau.SHADER_UNLIT, false);
            CreerMateriau(dossierAssets + "/" + FabriqueMateriau.RESOURCE_ADDITIF + ".mat",
                          FabriqueMateriau.SHADER_PARTICULES, true);

            AssetDatabase.Refresh();
            Debug.Log("MATERIAUX_OK");
        }

        private static void CreerMateriau(string chemin, string nomShader, bool additif)
        {
            Shader shader = Shader.Find(nomShader);
            if (shader == null)
            {
                Debug.LogWarning("Shader introuvable : " + nomShader);
                return;
            }

            // Un asset existant doit etre remplace, sinon CreateAsset echoue.
            AssetDatabase.DeleteAsset(chemin);

            var materiau = new Material(shader);
            materiau.SetColor("_BaseColor", Color.white);
            if (additif) FabriqueMateriau.ConfigurerAdditif(materiau);
            AssetDatabase.CreateAsset(materiau, chemin);
        }

        /// <summary>
        /// Cree une scene vide contenant un seul objet : AssembleurJeu.
        /// Tout le decor est ensuite construit par le code a l'execution.
        /// </summary>
        public static void CreerScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var racine = new GameObject("JeuPingPong");
            racine.AddComponent<AssembleurJeu>();

            string cheminComplet = RacineProjet + "/" + CheminScene;
            Directory.CreateDirectory(Path.GetDirectoryName(cheminComplet));
            EditorSceneManager.SaveScene(scene, cheminComplet);

            EditorBuildSettings.scenes = new[] {
                new EditorBuildSettingsScene(CheminScene, true)
            };

            AssetDatabase.Refresh();
            Debug.Log("SCENE_OK " + CheminScene);
        }


        /// <summary>Cree la scene, puis construit le jeu pour Linux ET Windows.</summary>
        public static void ConstruireLinuxEtWindows()
        {
            ConstruireTout();
            ConstruireWindows();
        }

        /// <summary>Construit le joueur Linux dans Build/Linux/.</summary>
        public static void ConstruireJoueur()
        {
            Construire(BuildTarget.StandaloneLinux64, "Linux", "PingPongIA.x86_64");
        }

        /// <summary>
        /// Construit le joueur Windows dans Build/Windows/ (il faut le module
        /// « Windows Build Support (Mono) » d'Unity).
        /// </summary>
        public static void ConstruireWindows()
        {
            Construire(BuildTarget.StandaloneWindows64, "Windows", "PingPongIA.exe");
        }

        private static void Construire(BuildTarget cible, string dossier, string executable)
        {
            string outDir = RacineProjet + "/Build/" + dossier;
            Directory.CreateDirectory(outDir);

            var opts = new BuildPlayerOptions
            {
                scenes = new[] { CheminScene },
                locationPathName = outDir + "/" + executable,
                target = cible,
                options = BuildOptions.None
            };

            var report = BuildPipeline.BuildPlayer(opts);
            Debug.Log("BUILD_RESULT " + dossier + " " + report.summary.result + " size=" + report.summary.totalSize);
        }
    }
}
