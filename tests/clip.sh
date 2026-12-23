#!/usr/bin/env bash
# Films the beam with sound in a running test game: phone, fault with hits, Flashlight item. One mp4 per take plus all.mp4.
#   bash TightBeam/tests/clip.sh <slot> <folder> [phone|fault|torch]
# Needs a Debug build, a loaded save, session.ps1 -Full and Workspace/tools/film/window-size.ps1 at 1920x1080.
set -u
slot=$1; out=$2; only=${3:-}
film="$(cd "$(dirname "$0")/../.." && pwd)/Workspace/tools/film/film.py"
at="!tp -67 -1.4 -37.8 --yaw"   # sidewalk by the canal, across from a wall
failed=0
take() { local name=$1; shift; [ -n "$only" ] && [ "$only" != "$name" ] && return; python "$film" --slot "$slot" --out "$out" --name "$name" "$@" || failed=1; }

take phone --seconds 14 --pre "!time 2330" --pre "tbitem 0" --pre "tbon" --pre "tbair 0" --pre "tbnoise 0" --pre "tbfocus 0.35" --pre "$at 205" --pre "tboff" \
  --at 1.0 "tbkey" --at 2.6 "tbwalk 0 18 2.2" --at 5.4 "tbfocus 0" --at 6.8 "tbfocus 0.9" --at 8.2 "tbfocus 0.35" --at 9.2 "tbwalk 2.4 30 4"
take fault --seconds 13 --pre "!time 2330" --pre "tbitem 0" --pre "tbon" --pre "tbair 0.6" --pre "tbfocus 0.35" --pre "$at 240" \
  --at 1.0 "tbnoise 0.8" --at 3.6 "tbnoise 0" --at 4.2 "tbfault cut 0" --at 6.4 "tbkey" --at 7.5 "tbkey" --at 8.5 "tbkey" --at 9.5 "tbkey"
take torch --seconds 13 --pre "!time 2330" --pre "tbnoise 0" --pre "tbon" --pre "give flashlight 1" --pre "tbitem 1" --pre "tbon" --pre "tbair 0.3" --pre "tbfocus 0.35" --pre "$at 240" --pre "tboff" \
  --at 1.0 "tbkey" --at 2.6 "tbwalk 0 -18 2" --at 5.0 "tbfocus 0" --at 6.4 "tbfocus 0.5" --at 7.4 "tbwalk 2.4 25 3.4" --at 11.4 "tbkey"

if [ -z "$only" ]; then
  ffmpeg -y -v error -i "$out/phone.mp4" -i "$out/fault.mp4" -i "$out/torch.mp4" \
    -filter_complex "[0:v][0:a][1:v][1:a][2:v][2:a]concat=n=3:v=1:a=1" -c:v libx264 -crf 20 -pix_fmt yuv420p -c:a aac -b:a 192k "$out/all.mp4" || failed=1
fi
exit $failed
