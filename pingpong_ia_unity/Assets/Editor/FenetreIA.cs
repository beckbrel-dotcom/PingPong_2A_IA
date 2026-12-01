using System.IO;
using UnityEditor;
using UnityEngine;

namespace PingPongIA.EditorTools
{
    /// <summary>
    /// Fenêtre « Ping-Pong IA » (menu Ping-Pong IA &gt; Entraîner et comparer) :
    /// entraîner une IA et lancer le tournoi depuis l'éditeur, sans ligne de
    /// commande (Windows, Linux ou macOS). Mêmes calculs que les options
    /// -entrainer et -tournoi du jeu construit.
    /// </summary>
    public class FenetreIA : EditorWindow
    {
        private int _profil;
        private int _points = 300000;
        private float _bonus = -1f;
        private int _pointsTournoi = 3000;
        private bool _continuer;

        [MenuItem("Ping-Pong IA/Entraîner et comparer les IA")]
        public static void Ouvrir()
        {
            GetWindow<FenetreIA>("Ping-Pong IA").minSize = new Vector2(380, 330);
        }

        private void OnGUI()
        {
            string[] ids = new string[ProfilsIA.Liste.Length];
            for (int i = 0; i < ids.Length; i++) ids[i] = ProfilsIA.Liste[i].nom + "  (" + ProfilsIA.Liste[i].id + ")";

            EditorGUILayout.LabelField("Entraîner une IA (contre elle-même)", EditorStyles.boldLabel);
            _profil = EditorGUILayout.Popup("IA", _profil, ids);
            ProfilIA p = ProfilsIA.Profil(_profil);
            _points = Mathf.Max(1000, EditorGUILayout.IntField("Points à jouer", _points));
            if (p.creer == null && p.bonusAttaque > 0f)
            {
                if (_bonus < 0f) _bonus = p.bonusAttaque;
                _bonus = Mathf.Max(0f, EditorGUILayout.FloatField("Bonus d'attaque", _bonus));
            }
            _continuer = EditorGUILayout.Toggle("Partir de sa mémoire actuelle", _continuer);
            string memoire = "Assets/Resources/" + p.ressource + ".txt";
            string courbe = "ResultatsIA/courbe_" + p.id + ".csv";
            EditorGUILayout.HelpBox("Mémoire écrite dans " + memoire + "\nCourbe d'apprentissage : " + courbe +
                                    "\nL'éditeur reste figé pendant le calcul (environ 1 min pour 300 000 points).",
                                    MessageType.None);
            if (GUILayout.Button("Entraîner " + p.nom)) Entrainer(p, memoire, courbe);

            EditorGUILayout.Space(14);
            EditorGUILayout.LabelField("Tournoi entre toutes les IA de ProfilsIA.Liste", EditorStyles.boldLabel);
            _pointsTournoi = Mathf.Max(100, EditorGUILayout.IntField("Points par rencontre", _pointsTournoi));
            EditorGUILayout.HelpBox("Résultats dans ResultatsIA/tournoi_ia.csv (et dans la console) :\n" +
                                    "score = 0,7 × victoires + 0,3 × (réaction la plus rapide / sa réaction).",
                                    MessageType.None);
            if (GUILayout.Button("Lancer le tournoi")) Tournoi();
        }

        private void Entrainer(ProfilIA p, string memoire, string courbe)
        {
            Directory.CreateDirectory("ResultatsIA");
            float bonusAvant = p.bonusAttaque;
            if (p.creer == null && p.bonusAttaque > 0f && _bonus >= 0f) p.bonusAttaque = _bonus;
            EntrainementIA.profil = _profil;
            EntrainementIA.points = _points;
            EntrainementIA.sortie = memoire;
            EntrainementIA.courbe = courbe;
            EntrainementIA.depart = _continuer ? memoire : null;
            try
            {
                EditorUtility.DisplayProgressBar("Ping-Pong IA", "Entraînement de " + p.nom + "…", 0.5f);
                EntrainementIA.Lancer();
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                EntrainementIA.points = 0;
                p.bonusAttaque = bonusAvant;
                CerveauIA.Oublier();
                AssetDatabase.Refresh();
            }
            Debug.Log("Entraînement fini : " + memoire + " et " + courbe);
        }

        private void Tournoi()
        {
            Directory.CreateDirectory("ResultatsIA");
            CerveauIA.Oublier();
            CerveauIA.dossier = null;
            EntrainementIA.tournoi = _pointsTournoi;
            EntrainementIA.sortie = "ResultatsIA/tournoi_ia.csv";
            try
            {
                EditorUtility.DisplayProgressBar("Ping-Pong IA", "Tournoi en cours…", 0.5f);
                EntrainementIA.Tournoi();
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                EntrainementIA.tournoi = 0;
                CerveauIA.livresSeulement = false;
                CerveauIA.Oublier();
            }
            Debug.Log("Tournoi fini : ResultatsIA/tournoi_ia.csv");
        }
    }
}
