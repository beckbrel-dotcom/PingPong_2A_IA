# Résultats des IA

Ce dossier contient les données produites par l'entraînement et le tournoi.

| Fichier ou dossier | Contenu |
|---|---|
| `tournoi_ia.csv` | Le tournoi officiel : rencontres, score de chaque IA (victoires et réaction), situations par hauteur de balle et IA la plus performante. |
| `courbe_<ia>.csv` | La courbe d'apprentissage de chaque IA : polyvalente, attaquante, prudente et reactive (600 000 points, ligue à partir de 300 000). |
| `profilage.txt` | Les mesures d'un vrai match : images par seconde, processeur, mémoire vive, temps de décision. |
| `entrainement/log_*.txt` | Les journaux de l'entraînement de chaque IA et du tournoi. |

Les cerveaux entraînés, utilisés par le jeu et par le tournoi, sont dans
`Assets/Resources/CerveauIA*.txt`.
