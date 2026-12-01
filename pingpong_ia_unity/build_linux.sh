#!/bin/bash
# Construit le joueur Linux du jeu dans une copie temporaire du projet,
# pour ne pas perturber l'editeur Unity ouvert sur le projet principal.
#
#   bash build_linux.sh             -> Build/Linux/PingPongIA.x86_64 (avec les IA)
#   bash build_linux.sh tous        -> Build/Linux/ et Build/Windows/PingPongIA.exe

set -u

VARIANTE="${1:-complet}"
METHODE="PingPongIA.EditorTools.BuildLinux.ConstruireTout"
SORTIES="Linux"
if [ "$VARIANTE" = "tous" ]; then
  METHODE="PingPongIA.EditorTools.BuildLinux.ConstruireLinuxEtWindows"
  SORTIES="Linux Windows"
fi

# Le projet : le dossier de ce script (fonctionne chez chacun).
SRC="$(cd "$(dirname "$0")" && pwd)"
# Dossier de travail : il faut conserver le cache Library (shaders deja
# compiles), sinon chaque build recompile 24 000 variantes de shaders.
# Un dossier horodate unique evite les fichiers de verrou residuels.
DST="$(dirname "$SRC")/build_tmp"
UNITY="$HOME/Unity/Hub/Editor/2022.3.12f1/Editor/Unity"
LOG="/tmp/unity_build_linux.log"

# Contournement libxml2.so.2 (cf. memoire "Poste Unity Linux").
export LD_LIBRARY_PATH="$HOME/.local/lib/compat"
# Un TMPDIR vide fait chercher a Unity le canal de licence au mauvais endroit.
[ -z "${TMPDIR:-}" ] && unset TMPDIR

echo "--- copie du projet vers $DST ---"
mkdir -p "$DST"
# On repart d'un dossier Assets propre : un fichier supprime du projet
# ne doit pas survivre dans la copie (le cache Library, lui, est garde).
rm -rf "$DST/Assets" "$DST/Packages"
cp -r "$SRC/Assets" "$DST/Assets"
cp -r "$SRC/ProjectSettings/." "$DST/ProjectSettings/"
cp -r "$SRC/Packages" "$DST/Packages"

# L'editeur Unity du projet principal peut importer de nouveaux assets
# (.cs et .meta) pendant la copie. On attend que l'arborescence soit
# stable, sinon la compilation du build part sur un etat incoherent.
echo "--- stabilisation de la copie ---"
for i in $(seq 1 10); do
  EMPREINTE=$(find "$DST/Assets/Scripts" -type f -printf '%s %p\n' 2>/dev/null | sort | md5sum)
  sleep 3
  NOUVELLE=$(find "$DST/Assets/Scripts" -type f -printf '%s %p\n' 2>/dev/null | sort | md5sum)
  if [ "$EMPREINTE" = "$NOUVELLE" ]; then
    break
  fi
done

# Le client de licence livre avec l'editeur plante sur ce noyau (pile
# executable refusee) : on lance celui du Unity Hub, sous le nom de canal
# que l'editeur attend. Il s'arrete tout seul apres le build.
LICENCE="$HOME/.config/unityhub/external-modules/licensingClient/Unity.Licensing.Client"
if [ ! -S "/tmp/Unity-LicenseClient-$USER.sock" ] && [ -x "$LICENCE" ]; then
  echo "--- client de licence ---"
  nohup "$LICENCE" --namedPipe "Unity-LicenseClient-$USER" > /dev/null 2>&1 &
  sleep 8
fi

echo "--- build batch ---"
"$UNITY" -batchmode -quit -nographics \
  -projectPath "$DST" \
  -executeMethod "$METHODE" \
  -logFile "$LOG"

echo "--- resultat ---"
grep -E "SCENE_OK|BUILD_RESULT|error CS" "$LOG" | tail -20

# On recopie les artefacts dans le projet principal.
mkdir -p "$SRC/Build"
for SORTIE in $SORTIES; do
  if [ -d "$DST/Build/$SORTIE" ]; then
    rm -rf "$SRC/Build/$SORTIE"
    mkdir -p "$SRC/Build/$SORTIE"
    cp -r "$DST/Build/$SORTIE/." "$SRC/Build/$SORTIE/"
    # Fichiers de debogage : inutiles pour jouer.
    rm -rf "$SRC/Build/$SORTIE"/*_s.debug "$SRC/Build/$SORTIE"/*DoNotShip*
    ls -la "$SRC/Build/$SORTIE"
  fi
done

# Les reglages d'import (.meta) et les prefabs des humains, generes par
# le build, reviennent dans le projet principal : le build suivant ne
# reimporte pas tout, et le projet s'ouvre tel quel dans l'editeur.
if [ -d "$DST/Assets/Resources/Humains" ]; then
  rm -rf "$SRC/Assets/Resources/Humains"
  cp -r "$DST/Assets/Resources/Humains" "$SRC/Assets/Resources/"
  cp "$DST/Assets/Resources/Humains.meta" "$SRC/Assets/Resources/" 2>/dev/null
  (cd "$DST/Assets" && find Humains Humains.meta -name '*.meta' -exec cp --parents {} "$SRC/Assets/" \;)
fi

# La scene et les reglages de build sont utiles dans le projet principal.
if [ -f "$DST/Assets/Scenes/JeuPingPong.unity" ]; then
  mkdir -p "$SRC/Assets/Scenes"
  cp "$DST/Assets/Scenes/JeuPingPong.unity" "$SRC/Assets/Scenes/"
  cp "$DST/Assets/Scenes/JeuPingPong.unity.meta" "$SRC/Assets/Scenes/" 2>/dev/null
  cp "$DST/ProjectSettings/EditorBuildSettings.asset" "$SRC/ProjectSettings/"
fi
