#!/bin/sh
set -eu

assets=$1
version=$2
rid=$3
image_arch=$4
work=$(mktemp -d)
export SDL_VIDEODRIVER=dummy SDL_AUDIODRIVER=dummy SDL_RENDER_DRIVER=software
export AOW_VERIFY_BUNDLED_MUSIC=1
cd "$work"
cp "$assets/OpenAoW-$version-$image_arch.AppImage" ./OpenAoW.AppImage
chmod 755 ./OpenAoW.AppImage
./OpenAoW.AppImage --appimage-extract-and-run --verify-sdl --mute --out "$work/image-check"
tar -xzf "$assets/OpenAoW-$version-$rid.tar.gz"
./OpenAoW/OpenAoW --verify-sdl --mute --out "$work/tar-check"
