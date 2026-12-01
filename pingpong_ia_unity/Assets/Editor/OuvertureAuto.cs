using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PingPongIA.EditorTools
{
    /// <summary>
    /// Ouvre la scene du jeu et passe en mode Play automatiquement, pour
    /// que la page d'accueil s'affiche des le lancement de l'editeur.
    ///
    /// Important : chaque fois qu'on recompile un script, Unity QUITTE le
    /// mode Play. Ce script relance donc le jeu a chaque rechargement de
    /// domaine, sinon la page d'accueil disparait apres chaque modification.
    /// </summary>
    public static class OuvertureAuto
    {
        private const string SceneJeu = "Assets/Scenes/JeuPingPong.unity";

        [MenuItem("PingPong/Ouvrir la scene et lancer le jeu")]
        public static void OuvrirEtJouer()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            EditorSceneManager.OpenScene(SceneJeu);
            EditorApplication.delayCall += LancerLeJeu;
            Debug.Log("[OuvertureAuto] Scene ouverte : " + SceneJeu);
        }

        /// <summary>
        /// Amene la vue Game au premier plan, pour que la page d'accueil
        /// soit bien visible dans l'editeur.
        /// </summary>
        [MenuItem("PingPong/Afficher la vue Game")]
        public static void AfficherVueGame()
        {
            EditorApplication.ExecuteMenuItem("Window/General/Game");
            EditorApplication.delayCall += AncrerVueGame;
        }

        private static void AncrerVueGame()
        {
            EditorWindow[] fenetres = Resources.FindObjectsOfTypeAll<EditorWindow>();
            for (int i = 0; i < fenetres.Length; i++)
            {
                if (fenetres[i].GetType().Name != "GameView") continue;
                fenetres[i].Show();
                fenetres[i].Focus();
                fenetres[i].maximized = true;
                fenetres[i].Repaint();
                return;
            }
        }

        private static void LancerLeJeu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            EditorApplication.isPlaying = true;
        }

        /// <summary>
        /// Relance le jeu apres une recompilation (qui fait sortir du mode
        /// Play), en rouvrant d'abord la scene du jeu.
        /// </summary>
        private static void RelancerLeJeu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            EditorSceneManager.OpenScene(SceneJeu);
            EditorApplication.delayCall += LancerLeJeu;
            Debug.Log("[OuvertureAuto] Scene ouverte : " + SceneJeu);
        }
    }
}
