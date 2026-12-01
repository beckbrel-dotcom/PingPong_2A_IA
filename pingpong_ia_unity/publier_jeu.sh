#!/bin/bash
# Zippe le jeu construit (Build/Linux et Build/Windows) et le met dans une
# Release GitHub : le groupe et le prof le téléchargent sans installer Unity.
#
#   bash publier_jeu.sh v1.0 ["Notes de version"]
#
# Il faut d'abord construire le jeu (bash build_linux.sh tous) et être
# connecté à GitHub (gh auth login).
set -eu
VERSION="${1:?Donner un numéro de version, par exemple v1.0}"
NOTES="${2:-Jeu prêt à lancer : décompresser, puis lancer PingPongIA.exe (Windows) ou ./PingPongIA.x86_64 (Linux).}"
SRC="$(cd "$(dirname "$0")" && pwd)"
TMP="$(mktemp -d)"
FICHIERS=()
for OS in Linux Windows; do
  if [ -d "$SRC/Build/$OS" ]; then
    (cd "$SRC/Build" && zip -qr -9 "$TMP/PingPongIA_$OS.zip" "$OS" -x "*_s.debug" "*DoNotShip*" "*/ResultatsIA/*")
    FICHIERS+=("$TMP/PingPongIA_$OS.zip")
    echo "$OS : $(du -h "$TMP/PingPongIA_$OS.zip" | cut -f1)"
  else
    echo "Pas de Build/$OS (lancer bash build_linux.sh tous)"
  fi
done
[ ${#FICHIERS[@]} -gt 0 ] || { echo "Rien à publier."; exit 1; }
if gh release view "$VERSION" > /dev/null 2>&1; then
  gh release upload "$VERSION" "${FICHIERS[@]}" --clobber
else
  gh release create "$VERSION" "${FICHIERS[@]}" --title "Ping-Pong IA $VERSION" --notes "$NOTES"
fi
rm -rf "$TMP"
