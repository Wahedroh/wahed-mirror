#!/usr/bin/env bash
# Build UxPlay in an MSYS2 UCRT64 shell and collect a portable bundle:
#   <outdir>/bin/uxplay.exe + DLLs, <outdir>/lib/gstreamer-1.0/*.dll, <outdir>/libexec/gstreamer-1.0/gst-plugin-scanner.exe
# Usage: bash bundle-uxplay.sh <outdir>
set -euo pipefail

UXPLAY_COMMIT=dcbeb072d537521037d9a3f99e9ce00cf0a93b71
OUT="${1:?usage: bundle-uxplay.sh <outdir>}"
: "${MINGW_PREFIX:?run inside an MSYS2 UCRT64 shell}"

WORK="$(mktemp -d)"
git clone --quiet https://github.com/FDH2/UxPlay "$WORK/UxPlay"
git -C "$WORK/UxPlay" checkout --quiet "$UXPLAY_COMMIT"
cmake -S "$WORK/UxPlay" -B "$WORK/build" -G Ninja -DCMAKE_BUILD_TYPE=Release
ninja -C "$WORK/build"

mkdir -p "$OUT/bin" "$OUT/lib/gstreamer-1.0" "$OUT/libexec/gstreamer-1.0" "$OUT/licenses"
cp "$WORK/build/uxplay.exe" "$OUT/bin/"
cp "$MINGW_PREFIX/bin/gst-inspect-1.0.exe" "$OUT/bin/"          # diagnostics: list plugins
cp "$MINGW_PREFIX"/lib/gstreamer-1.0/*.dll "$OUT/lib/gstreamer-1.0/"
cp "$MINGW_PREFIX/libexec/gstreamer-1.0/gst-plugin-scanner.exe" "$OUT/libexec/gstreamer-1.0/"
cp "$WORK/UxPlay/LICENSE" "$OUT/licenses/UxPlay-LICENSE.txt"

# Copy every MSYS2 DLL that the executables or plugins load (ldd lists transitive deps).
for f in "$OUT"/bin/*.exe "$OUT"/libexec/gstreamer-1.0/*.exe "$OUT"/lib/gstreamer-1.0/*.dll; do
  ldd "$f" | awk '{print $3}' | grep -i "^$MINGW_PREFIX/bin/" || true
done | sort -u | while read -r dll; do
  cp -n "$dll" "$OUT/bin/"
done

for required in bin/uxplay.exe lib/gstreamer-1.0/libgstd3d11.dll lib/gstreamer-1.0/libgstlibav.dll; do
  [ -f "$OUT/$required" ] || { echo "missing $required" >&2; exit 1; }
done
echo "bundle ready: $(find "$OUT" -type f | wc -l) files, $(du -sh "$OUT" | cut -f1)"
