# Ping-Pong IA — tennis de table 3D sous Unity

Projet du cours *Intelligence artificielle et apprentissage par renforcement*
(ENSISA 2A, 2026-2027). Un jeu de tennis de table en 3D, écrit en C# sous
Unity 2022.3.12f1 (URP), dans lequel une intelligence artificielle « libre »
(sans modèle) apprend à jouer, contre elle-même ou contre un joueur.

## Jouer sans installer Unity

Le jeu prêt à lancer se télécharge dans la page **Releases** du dépôt GitHub
(colonne de droite), en deux versions :

- **Windows** : décompresser `PingPongIA_Windows.zip`, puis double-cliquer sur
  `PingPongIA.exe`. Si Windows SmartScreen bloque le lancement, cliquer sur
  *Informations complémentaires*, puis sur *Exécuter quand même*.
- **Linux** : décompresser `PingPongIA_Linux.zip`, puis lancer
  `./PingPongIA.x86_64`.

Ces versions contiennent tout : les deux IA du jeu, les commandes d'entraînement
et le tournoi (voir plus bas). Unity n'est nécessaire que pour modifier le code
(voir `GUIDE_IA.md`).

## Organisation du projet

| Dossier ou fichier | Ce qu'il contient |
|---|---|
| `README.md` | Ce fichier : le jeu, les IA, les commandes. |
| `GUIDE_IA.md` | Comment chaque membre du groupe ajoute son IA. |
| `build_linux.sh` | Construit le jeu (`bash build_linux.sh tous` : Linux et Windows, dans `Build/`). |
| `publier_jeu.sh` | Zippe les jeux construits et les met dans une Release GitHub. |
| **Le jeu (Unity)** | |
| `Assets/Scripts/ENSISA/Jeu/` | Les règles, l'arbitre, la physique de la balle, les raquettes, les commandes du joueur, le point d'entrée (`AssembleurJeu.cs`). |
| `Assets/Scripts/ENSISA/IA/` | Les IA : `JoueurIA.cs` (ce que toute IA doit faire), `IALibre.cs` (Q(λ), profils, entraînement, tournoi), `ControleurIA.cs` (branche une IA sur une raquette), `IAModele.cs` (modèle pour ajouter une IA). |
| `Assets/Scripts/ENSISA/Decor/` | L'arène, la caméra, les personnages, les effets et le générique. |
| `Assets/Scripts/ENSISA/Son/` | Les sons synthétisés et le speaker. |
| `Assets/Scripts/ENSISA/Interface/` | Les menus, l'affichage du match et la navigation au clavier ou à la manette. |
| `Assets/Editor/` | Les outils de l'éditeur : construction, fenêtre « Entraîner et comparer les IA », préparation des humains. |
| `Assets/Resources/` | Les cerveaux entraînés des IA (`CerveauIA*.txt`) et les humains préparés. |
| `Assets/Humains/` | Les modèles 3D, animations et textures des joueurs (Rocketbox). |
| `Assets/Scenes/JeuPingPong.unity` | La scène du jeu. |
| `Assets/Settings/` | Les réglages du rendu (URP). |
| `Packages/`, `ProjectSettings/` | Les réglages Unity. |
| **Les résultats et les livrables** | |
| `ResultatsIA/` | Le tournoi, les courbes d'apprentissage, le profilage et les journaux d'entraînement. |
| `Documents/` | Les exigences du prof et la justification des IA (PDF). |
| `Outils/` | Le générateur de la justification. |

Chaque dossier contient un fichier `LISEZMOI.md` qui détaille son contenu.

## Ce que fait le jeu

- Table, filet et balle aux dimensions officielles ; arène, gradins, public
  animé, néons, post-traitement (bloom), traînée de balle, étincelles, ondes
  de choc, ralenti sur les points, sons synthétisés.
- Physique en unités SI : gravité, frottement de l'air, effet Magnus,
  rebonds sur la table, le filet et le sol.
- Règles du tennis de table (ITTF) : premier serveur tiré au sort ; service
  lancé verticalement d'au moins 16 cm (environ 20 cm) depuis derrière la
  ligne de fond, frappé en redescendant, avec deux rebonds ; « let » ; un seul
  rebond par camp ; pas de volée ; deux services chacun, puis un seul à partir
  de 10-10 ; deux points d'écart ; celui qui a servi en premier une manche
  reçoit en premier la suivante ; formats officiels (2, 3 ou 4 manches
  gagnantes).
- **Changement de côté** : après chaque manche (après la serviette), et dans
  la manche décisive dès qu'un joueur atteint 5 points, les deux joueurs
  traversent à pied jusqu'à l'autre bout de la table, chacun dans son couloir.
  Chacun garde son score, ses manches, ses statistiques, sa couleur, ses
  touches ou son IA (avec ce qu'elle a appris) et son tour de service.
- Menu complet : Match, Démonstration IA, Options, Aide, Quitter.
- Écran de sélection : pour chaque côté, on choisit le personnage (six
  joueurs de légende, modèles 3D humains réalistes et animés), le pilote
  (joueur ou IA Libre) et la couleur (huit couleurs ; elle teinte
  la raquette, l'anneau au sol, les néons de l'arène et le tableau de score).
  Le personnage choisi fait son numéro : danse sous un projecteur, gros plan
  de la caméra, ses supporters se lèvent.
- Public réaliste d'environ 300 supporters. Chaque moitié de salle soutient
  le joueur de son côté : elle se lève et agite ses bâtons lumineux quand
  son favori marque, et fait la fête quand il gagne le match.
- Trois modes : IA contre IA, joueur contre IA, joueur contre joueur.
- Option « obstacles » : deux sphères flottent au-dessus du filet et
  dévient la balle (règle ajoutée pour compliquer le jeu).
- Mesures affichées en direct : images par seconde, processeur, mémoire vive du
  processus (et son pic), temps de décision et de réaction de l'IA, son expérience
  (points vécus, taux d'exploration, placements essayés), statistiques
  du match.

## L'IA Libre (sans modèle)

Les IA du jeu sont des **IA Libres**, *model-free* au sens
confirmé par l'encadrant : elles apprennent seules par essais et erreurs, ne
connaissent ni la physique, ni les règles, ni les dimensions de la table, mais
ont accès à **toutes les actions** (`IALibre.cs`).

Elle ne reçoit que :
- ce qu'elle voit : la position et la vitesse de la balle, toutes les 0,1 s ;
- son propre corps : son côté et sa raquette ;
- la récompense de l'arbitre : +1 point gagné, −1 point perdu.

Elle agit en plaçant sa raquette et en donnant directement une vitesse et un
effet à la balle (aucune visée assistée). **Aucune règle ni aucun comportement
écrit à la main** : on ne lui dit pas à qui c'est le tour, ni où se placer, ni
qu'il faut laisser rebondir la balle. Sa raquette touche la balle dès qu'elle
est à portée ; une volée est une faute que l'arbitre sanctionne, et elle
apprend seule à l'éviter. Tout est appris par **Q(λ)** : à la fin du point,
la récompense remonte toutes les décisions du point par le retour λ
(G = r + γ [(1 − λ) max Q(s′,·) + λ G′], λ = 0,8, γ = 0,8 par seconde ;
exploration ε de 100 % à 3 %). Toutes les cases sont des grilles régulières,
aucune n'est tirée de la table ou des règles :

| Quoi | Situations × actions |
| --- | --- |
| Se placer (à chaque regard sur la balle) | 576 situations (où est la balle sur la longueur et en hauteur, arrive ou repart, monte ou descend, part à gauche ou à droite) × 140 destinations (profondeur sur toute la zone du bras, écart à la balle vue de 0 à 80 cm). |
| Frapper | 144 situations (hauteur, largeur, distance, monte ou descend) × 432 coups bruts (8 vitesses vers l'avant ou l'arrière × 6 vers le haut ou le bas × 3 sur le côté × coupé, sans effet ou lifté). |
| Servir | 4 situations × les mêmes 432 coups. |

### Deux IA dans le jeu, quatre candidates au tournoi

Le jeu propose **deux IA** pour le mode IA contre IA : **la plus performante**
(forte partout, aujourd'hui la Réactive) et **l'Attaquante** (forte dans
certaines situations : elle lifte le plus, et excelle sur les balles mi-hautes).

Pour désigner **l'IA la plus performante**, quatre variantes de l'IA Libre,
toutes sans modèle (mêmes observations, mêmes coups, même récompense), sont
entraînées 300 000 points contre elles-mêmes (la Réactive en joue 300 000 de
plus, en ligue) puis s'affrontent dans un tournoi :

| IA | Méthode | Particularité |
| --- | --- | --- |
| Polyvalente | Q(λ) | la référence (regard toutes les 0,1 s) |
| Attaquante | Q(λ) + bonus | spécialisée, tous les coups permis : chaque coup rapide ou lifté qui passe rapporte plus (bonus 0,6, réglé par essais, `-bonus x`) |
| Prudente | SARSA(λ) | apprend du coup réellement joué : coups plus sûrs |
| Réactive | Q(λ) + ligue | regard toutes les 0,05 s, et entraînée contre elle-même puis aussi contre les trois autres IA figées et un partenaire « style humain » (robot lanceur de l'environnement qui frappe comme le joueur du jeu) : elle sait renvoyer tous les styles |

Le classement suit le compromis demandé entre taux de victoire et temps de
réaction : `score = 0,7 × taux de victoire + 0,3 × (réaction la plus rapide / sa réaction)`.
Voir `Documents/JUSTIFICATION_IA.pdf`
(résultats dans `ResultatsIA/tournoi_ia.csv`, dont le bloc `# situations` :
coups gagnants et fautes selon la hauteur de la balle) :

```bash
./Build/Linux/PingPongIA.x86_64 -batchmode -nographics -tournoi 3000 -sortie tournoi_ia.csv
./Build/Linux/PingPongIA.x86_64 -batchmode -nographics -entrainer 300000 -profil attaquante -bonus 0.6 -sortie cerveau.txt
./Build/Linux/PingPongIA.x86_64 -batchmode -nographics -entrainer 600000 -profil reactive -sortie cerveau.txt   # ligue à mi-parcours
```

Dans le menu, la ligne PILOTE fait défiler : Joueur, la Réactive, l'Attaquante
(`-ia reactive,attaquante` en ligne de commande, qui accepte aussi les deux
candidates de l'étude). La justification se régénère avec
`python3 Outils/documents/generer_justification.py`.

**Entraînement.** Un environnement d'entraînement (comme un « gym »)
rejoue très vite, sans image, des dizaines de milliers de points de l'IA
contre elle-même, avec la même physique, les mêmes règles et le même
mouvement de raquette que le jeu :

```bash
./Build/Linux/PingPongIA.x86_64 -batchmode -nographics -entrainer 300000 \
    -sortie cerveau.txt -courbe courbe.csv
```

Le cerveau entraîné est livré avec le jeu (`Assets/Resources/CerveauIALibre.txt`)
et la courbe d'apprentissage est dans `ResultatsIA/courbe_polyvalente.csv`.
En match, l'IA joue ce qu'elle a appris à l'entraînement, sans exploration au
hasard et sans modifier son cerveau (comme au tournoi) ; `-cerveauneuf` la fait
partir d'un cerveau vide (pour montrer un débutant).

**Résultats** (Polyvalente, 300 000 points contre elle-même, environ 7 minutes
sur un PC ordinaire, moyennes par tranche de 1 000 points) :

| Points joués | Exploration | Services réussis | Balles touchées | Coups dans la table | Volées |
| ---: | ---: | ---: | ---: | ---: | ---: |
| 10 000 | 85 % | 19 % | 47 % | 4 % | 0,9 % |
| 50 000 | 44 % | 61 % | 74 % | 47 % | 1,8 % |
| 100 000 | 19 % | 80 % | 57 % | 67 % | 4,9 % |
| 300 000 | 3 % | 67 % | 74 % | 68 % | 3,0 % |

Au début, l'IA joue au hasard : elle rate ses services et presque tous ses
coups. À la fin, elle a découvert seule les règles qui comptent pour elle :
services valables, balle laissée rebondir, coups dans la table. Selon le
profil, elle touche de 72 à 96 % des balles en fin d'entraînement.

Chaque match terminé ajoute une ligne à
`~/.config/unity3d/DefaultCompany/PingPongIA/matchs.csv` (vainqueur, coups
gagnants, fautes, échange moyen, temps de décision, mémoire vive).

Pour rejouer une série sans intervention :

```bash
./Build/Linux/PingPongIA.x86_64 -auto -vitesse 4 -points 11 -manches 3 -quitter
```

(`-mode` : 0 IA
contre IA, 1 joueur contre IA, 2 joueur contre joueur ; `-obstacles` ;
`-personnages G,D` : personnages de gauche et de droite, de 0 à 5 ;
`-grosplan 0|1` : plan serré sur un joueur, `-grosplan 2|3` : sur sa main.)

## Travail en groupe : ajouter son IA

Le mode d'emploi est dans `GUIDE_IA.md`.

## Commandes

| Touche | Effet |
| --- | --- |
| Flèches ou `ZQSD` (ou souris) | Joueur contre IA : déplacer la raquette dans les quatre directions |
| `Espace` ou `Entrée` | Servir, puis frapper la balle quand elle arrive (la direction tenue oriente le coup) |
| `Maj` ou `X` | Smash |
| `ZQSD`, `Espace`, `Maj gauche` | Joueur 1 (joueur contre joueur) |
| Flèches, `Entrée`, `Maj droite` | Joueur 2 (joueur contre joueur) |
| Manette : stick ou croix, `A`/`X`, `B`, `Start` | Déplacer, servir et frapper, smasher, pause (manette 1 = joueur 1, manette 2 = joueur 2) |
| Menus : flèches, `Entrée`, `Échap` | Se déplacer, valider (gauche/droite change un réglage), revenir en arrière ; pareil à la manette |
| `F1` | Changer de mode |
| `C` | Changer de caméra (diffusion, dynamique, joueur, dessus) |
| `T` | Vitesse du temps (x1, x2, x4) |
| `O` | Obstacles |
| `Tab` | Afficher ou masquer les mesures |
| `Échap` | Pause |

Seule la hauteur de la raquette suit la balle automatiquement ; le joueur la
déplace lui-même sur la largeur et en profondeur, et la direction du coup
dépend de l'endroit où la balle touche la raquette.

## Architecture

Tout est construit par le code, dans `Assets/Scripts/ENSISA/`. Les scripts sont rangés
en `Jeu/`, `IA/`, `Decor/`, `Son/` et `Interface/`. La scène Unity ne contient
qu'un objet, `AssembleurJeu`.

| Fichier | Rôle |
| --- | --- |
| `ConfigJeu.cs` | Constantes (dimensions, physique, règles) et réglages de la partie. |
| `SimulateurBalle.cs` | Modèle physique pur : pas de temps, collisions, prévision d'interception, calcul de tir et de service. |
| `PhysiqueBalle.cs` | La balle du jeu : avance avec le simulateur, détecte frappes et obstacles. |
| `Raquette.cs` | Déplacement à vitesse limitée, visuel, animation. |
| `IALibre.cs` | L'IA Libre : son cerveau (Q(λ) : placement, frappe, service ; sauvegarde), le joueur qui l'incarne, et l'environnement d'entraînement. |
| `ControleurIA.cs` | Branche l'IA Libre sur une raquette : observations, coups, récompenses, temps de décision. |
| `ControleurJoueur.cs` | Commandes clavier et souris. |
| `GestionnaireMatch.cs` | L'arbitre : règles, score, manches, statistiques. |
| `ObstacleFlottant.cs` | Les obstacles. |
| `ConstructeurScene.cs` | Table, arène, public, lumières, post-traitement. |
| `ControleurCamera.cs` | Vues, suivi de la balle, tremblement. |
| `EffetsSecondaires.cs` | Particules, ralenti, sons synthétisés. |
| `Personnage.cs` | Les six joueurs (Mina, Mamadou, Becker, Sofia, Léa, Léo) : modèle 3D animé, raquette tenue dans la main droite (doigts refermés sur le manche, bras guidé par cinématique inverse), position de garde, réactions, numéro de présentation. |
| `Editor/PreparationHumains.cs` | Import des modèles humains, matériaux, animations, poses figées et allégées des supporters. |
| `OutilsUI.cs`, `InterfaceJeu.cs`, `MenuAccueil.cs` | Interface. |
| `FabriqueMateriau.cs` | Matériaux et textures générés. |
| `AssembleurJeu.cs` | Point d'entrée : crée et relie tout. |

## Lancer le jeu

Sans Unity, voir « Jouer sans installer Unity » en haut de ce fichier. Les
commandes `./Build/Linux/PingPongIA.x86_64 …` de ce fichier marchent aussi avec
le jeu téléchargé : remplacer le chemin par `./PingPongIA.x86_64` sous Linux,
ou par `PingPongIA.exe` sous Windows.

Avec Unity 2022.3.12f1 :

```bash
bash build_linux.sh tous              # construit Build/Linux/ et Build/Windows/
./Build/Linux/PingPongIA.x86_64       # lance le jeu
```

Dans l'éditeur : ouvrir `Assets/Scenes/JeuPingPong.unity` et appuyer sur Play.

## Licence et provenance

Code sous licence MIT. Le projet Unity de départ est
[re-xandria/cyberpunk-pong](https://github.com/re-xandria/cyberpunk-pong)
(MIT) : il ne reste de lui que le réglage URP du projet (`Assets/Settings/`). La police Comfortaa est sous licence SIL Open Font
License. Tout le reste (décor, effets, sons, interface) est généré par le
code de ce dépôt.

## Modèles humains

Les joueurs et les supporters viennent de la bibliothèque
[Microsoft Rocketbox](https://github.com/microsoft/Microsoft-Rocketbox)
(licence MIT, copie dans `Assets/Humains/LICENCE-Rocketbox.md`). Les textures
ont été réduites et converties en JPG/PNG. Les animations (attente, joie,
danse, position assise) viennent de la même bibliothèque.

## Nouveautés : commandes, générique, shows, speaker

- **Le joueur a la main** : c'est lui qui sert (`Espace`) et qui frappe. Dans
  OPTIONS, la ligne FRAPPE permet de revenir à la frappe automatique.
- **Tout se pilote au clavier ou à la manette**, menus compris (cadre doré
  autour du bouton sélectionné).
- **Générique d'ouverture** (`Generique.cs`) après le logo Unity : projet
  ENSISA, étudiants et encadrant. Une touche le passe ; `-sansgenerique` le
  supprime.
- **Shows** (`EffetsShow.cs`) : chaque personnage a ses effets quand on le
  choisit et quand il gagne (cœurs, flammes, orage, étoiles, virtualisation).
- **Speaker** (`AnnonceurVocal.cs`, clips dans `Resources/Voix`) : il annonce
  le service, le score de chaque manche et le vainqueur. Voix de synthèse
  hors ligne (Piper, `fr_FR-siwis-medium`, 44,1 kHz). Le match attend la fin
  d'une annonce avant de servir. Entre deux manches, chaque joueur va à sa
  chaise et s'essuie le visage avec sa serviette (`Personnage.Pause`).
- **Difficulté** (menu Options, ou `-difficulte 0|1|2`) : à toutes les
  difficultés, **le joueur déplace lui-même sa raquette** (seule la hauteur
  suit la balle) ; le jeu ne joue jamais à sa place. *Facile* : anneau qui
  montre où aller, grande portée, frappe tolérante, coups précis ; *Normal* (par défaut) : anneau, portée et tolérance
  moyennes, coups imprécis si la balle est prise sur le bord de la raquette ;
  *Difficile* : aucune aide. La difficulté ne règle que l'aide au joueur :
  **l'IA joue exactement de la même façon à tous les niveaux**.
- **Caméras** (touche C, ou `-vue 0|1|2|3`) : diffusion, dynamique, joueur,
  dessus. Toutes en plongée pour voir la profondeur de la table.
- **Aide au joueur** (Facile et Normal, `-sansaide` pour la couper) : un
  anneau lumineux montre où mettre la raquette ; il se resserre à l'approche
  de la balle et devient vert au moment de frapper. Un appui un peu tardif
  compte encore. `-essaihumain` simule un joueur humain imparfait et affiche
  la part de balles renvoyées (`ESSAI_HUMAIN` dans le journal).
- **Tenues de tennis** : tous les joueurs portent une tenue de tennis
  (haut technique, short ou jupe, chaussettes blanches, baskets, poignets
  éponge), sans aucune marque ; Mina et Sofia en débardeur dos nageur.
  Becker, Sofia et Léo portent une visière de tennis (dessus ouvert), et
  Mina et Sofia, dont les modèles ont des talons ou des ballerines, des
  baskets modelées sur leur pied : visières et baskets sont fabriquées et
  ajustées à chaque joueur par `Personnage.cs` (`AvecVisiere`, `AvecBaskets`).
  Les modèles en pantalon long (Mamadou, Becker, Sofia) ont les jambes
  affinées en jambes nues sous l'ourlet du short (`AvecShort`), et le haut de
  Mina n'a plus sa lanière de taille (`SansCeinture`). Les textures des
  tenues sont dans `Assets/Humains/Textures/`.
- **Fluidité** : si l'affichage passe sous 50 images/s, la finesse du rendu
  3D baisse automatiquement (l'interface reste nette).
