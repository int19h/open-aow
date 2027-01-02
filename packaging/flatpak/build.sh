#!/bin/sh
set -eu
stage=$1
output=$2
here=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)
cd "$stage"
flatpak remote-add --user --if-not-exists flathub https://flathub.org/repo/flathub.flatpakrepo
flatpak install --user --noninteractive --no-related flathub org.freedesktop.Sdk//25.08 org.freedesktop.Platform//25.08
flatpak-builder --user --disable-rofiles-fuse --repo=repo --default-branch=stable build io.github.int19h.OpenAoW.yml
flatpak build-bundle --runtime-repo=https://flathub.org/repo/flathub.flatpakrepo repo "$output" io.github.int19h.OpenAoW stable
flatpak install --user --noninteractive "$output"
flatpak run io.github.int19h.OpenAoW --help --mute
flatpak run --env=SDL_VIDEODRIVER=dummy --env=SDL_AUDIODRIVER=dummy --env=SDL_RENDER_DRIVER=software \
    --env=AOW_VERIFY_BUNDLED_MUSIC=1 \
    --command=sh io.github.int19h.OpenAoW -ec '
  test -r /app/lib/openaow/libopenmpt.so
  dependencies=$(ldd /app/lib/openaow/libopenmpt.so)
  printf "%s\n" "$dependencies"
  if printf "%s\n" "$dependencies" | grep -q "not found"; then exit 1; fi
  mkdir -p "$XDG_CACHE_HOME"
  OpenAoW --verify-sdl --mute --out "$XDG_CACHE_HOME"
'
sh "$here/../tests/flatpak_portal.sh"
flatpak uninstall --user --noninteractive io.github.int19h.OpenAoW
