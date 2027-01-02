#!/bin/sh
set -eu

app=io.github.int19h.OpenAoW
flatpak info --show-permissions "$app" | grep -F '~/.local/share/Steam:ro'

# Export the directory with the same persistent document grant as the file chooser.
fixture=$(mktemp -d)
printf '%s\n' 'OpenAoW portal probe' > "$fixture/sibling.txt"
document=$(flatpak document-export --unique --app="$app" --allow-read "$fixture")
trap 'flatpak document-unexport "$fixture"' EXIT
test -n "$document"
for launch in first restarted; do
    flatpak run --command=sh "$app" -ec '
        test "$(cat "$1/sibling.txt")" = "OpenAoW portal probe"
        test ! -w "$1/sibling.txt"
    ' sh "$document"
    printf 'Flatpak persistent folder is readable after %s launch\n' "$launch"
done
