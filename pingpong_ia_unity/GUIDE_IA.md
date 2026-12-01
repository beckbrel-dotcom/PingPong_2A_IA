# Ajouter son IA — guide du groupe

Chacun écrit une **IA sans modèle** (*model-free*), à côté de la Réactive et de
l'Attaquante. Le **tournoi** classe ensuite toutes les IA du groupe, et les
meilleures sont gardées dans le jeu rendu au prof.

## 1. Le projet

- **Jouer sans rien installer** : télécharger le jeu dans la page **Releases**
  du dépôt (Windows ou Linux). Voir `README.md`.
- **Modifier le code** (pour ajouter son IA, il faut Unity) :
  1. installer **Unity 2022.3.12f1** depuis Unity Hub (prendre exactement
     cette version) ;
  2. cloner le dépôt (`git clone …`), puis, dans le Hub, cliquer sur
     *Add project from disk* et choisir le dossier. La première ouverture
     prend du temps, car Unity recrée le dossier `Library`, qui n'est pas dans
     le dépôt.
  3. ouvrir `Assets/Scenes/JeuPingPong.unity`, puis appuyer sur ▶.
- **Entraîner et comparer** : menu **Ping-Pong IA › Entraîner et comparer les IA**.
- **Reconstruire le jeu** : `bash build_linux.sh tous` (Linux et Windows,
  dans `Build/`). Sous Windows, passer par *File › Build Settings › Build*.
- **À lire** :
  - `README.md` : le jeu ;
  - `Documents/JUSTIFICATION_IA.pdf` : le choix des IA ;
  - `Documents/EXIGENCES_PROF.pdf` : ce que demande le prof.

## 2. Écrire son IA

1. Copier `Assets/Scripts/ENSISA/IA/IAModele.cs` en `IA<Prenom>.cs`, puis renommer
   la classe : `public class IAAmine : JoueurIA`.
2. La déclarer dans `ProfilsIA.Liste` (`Assets/Scripts/ENSISA/IA/IALibre.cs`) :
   décommenter et adapter le bloc « AJOUTER UNE IA ».
   ```csharp
   new ProfilIA
   {
       id = "amine", nom = "Amine", ressource = "CerveauIAAmine", fichier = "cerveau_ia_amine.txt",
       reaction = 0.10f, creer = () => new IAAmine(),
       description = "Une phrase sur votre IA."
   },
   ```
   - Écrire l'`id` sans espace ni accent. Il doit être unique.
   - Ajouter `enJeu = true` pour la voir dans le menu du jeu.
3. Écrire les méthodes. Telle quelle, l'IA joue au hasard.
   - Exemple complet : la classe `AgentIA` de `IALibre.cs`. Elle fait tourner
     la Réactive et l'Attaquante, en Q(λ) avec trois tables :
     placement, frappe et service.

| Méthode | Appelée quand | Vous renvoyez |
|---|---|---|
| `Placer(balle, vitesse, raquette)` | à chaque regard sur la balle, toutes les `reaction` secondes | où mettre la raquette |
| `ChoisirCoup(balle, vitesse)` | quand la balle touche la raquette | un `CoupIA(avant, haut, cote, lift)` |
| `ChoisirService(balle)` | quand c'est à vous de servir | un `CoupIA` |
| `Recompense(gagne)` | à la fin du point | rien : c'est là qu'on apprend (+1 ou −1) |
| `Sauvegarder()` / `Charger(texte)` | après l'entraînement et au lancement | ce que l'IA a appris, en texte |

**Repère de l'IA.** C'est le même des deux côtés de la table :

- `x` est la distance au filet. Elle est positive de son côté (sa raquette est
  vers 1,57 m au repos).
- `y` est la hauteur.
- `z` est la position sur la largeur.
- `vitesse.x > 0` : la balle arrive vers elle.

**Coup.** Un coup se décrit par :

- `avant` : la vitesse vers l'adversaire, en m/s ;
- `haut` : la vitesse vers le haut, en m/s ;
- `cote` : la vitesse sur le côté, en m/s ;
- `lift` : l'effet, en rad/s (positif = lifté, négatif = coupé).

La vitesse d'un coup est limitée à 12 m/s. Toutes les IA ont la même
imprécision du geste.

**Astuce.** Mettre la mémoire dans un champ `static`. Pendant l'entraînement,
les deux côtés de la table apprennent alors ensemble.

## 3. Les règles (exigences du prof)

- **Sans modèle.** L'IA n'utilise que ce que ses méthodes reçoivent et la
  récompense.
  - Elle ne doit **pas** utiliser `SimulateurBalle` (la physique),
    `ConfigJeu` (les dimensions) ni `GestionnaireMatch` (les règles, le tour de
    jeu).
- **Aucune règle écrite à la main.** Pas de « si c'est mon tour… », ni de
  « attendre le rebond… ». L'arbitre punit les fautes, comme la volée, et l'IA
  doit l'apprendre seule.
- **Toutes les actions restent permises.** Pour spécialiser une IA, on passe
  uniquement par la récompense.
- **Algorithme libre**, sans se limiter au cours. Exemples : SARSA,
  Monte-Carlo, DQN, gradient de politique… La logique floue est exclue.
- Pour fusionner facilement le travail de chacun, garder son IA dans **son
  propre fichier**. Ne modifier le reste du jeu qu'après en avoir parlé au
  groupe.

## 4. Entraîner et mesurer

Dans la fenêtre **Ping-Pong IA › Entraîner et comparer les IA** :

- **Entraîner** : 300 000 points prennent environ 1 min avec une table Q.
  - La mémoire est écrite dans `Assets/Resources/CerveauIA<Prenom>.txt`.
  - La courbe d'apprentissage est écrite dans `ResultatsIA/courbe_<id>.csv`.
- **Tournoi** : toutes les IA de la liste se rencontrent, sans apprendre.
  - Le résultat est dans `ResultatsIA/tournoi_ia.csv`.

Avec l'exécutable Linux, les mêmes calculs se lancent en ligne de commande :

```bash
./Build/Linux/PingPongIA.x86_64 -batchmode -nographics -entrainer 300000 -profil amine \
   -sortie Assets/Resources/CerveauIAAmine.txt -courbe ResultatsIA/courbe_amine.csv
./Build/Linux/PingPongIA.x86_64 -batchmode -nographics -tournoi 3000 -sortie ResultatsIA/tournoi_ia.csv
```

L'exécutable ne contient que les IA compilées. Après avoir ajouté une IA, il faut le
reconstruire (`bash build_linux.sh`) pour pouvoir l'entraîner en ligne de commande.

Le **score** est celui demandé par le prof :

```
score = 0,7 × taux de victoire + 0,3 × (réaction la plus rapide / votre réaction)
réaction = intervalle entre deux regards (reaction du profil) + temps de décision moyen
```

Pour mémoire, le classement actuel est dans `ResultatsIA/tournoi_ia.csv` : la Réactive est
première avec un score de 0,844.

## 5. Mettre son IA en commun

Renvoyer trois éléments :

1. `IA<Prenom>.cs` ;
2. `CerveauIA<Prenom>.txt` ;
3. le bloc `ProfilIA`.

On peut aussi renvoyer directement le projet modifié. Le tournoi commun
(3 000 points par rencontre, graine fixe) désigne ensuite les IA gardées dans
la version rendue au prof.
