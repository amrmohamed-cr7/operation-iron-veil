#!/usr/bin/env bash
# Downloads the CC0 art pinned in assets/manifest.json into Assets/_Project/Art.
# Every entry records its source URL, author and licence; CREDITS.md is generated from the same file.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"

UA="IronVeil-CI/1.0 (+https://github.com/amrmohamed-cr7)"

python3 - <<'PY' > /tmp/asset_list.tsv
import json
manifest = json.load(open('assets/manifest.json'))
for entry in manifest['entries']:
    print('%s\t%s\t%s' % (entry['url'], entry['dest'], entry.get('unzip', '-')))
PY

total=0
while IFS=$'\t' read -r url dest unzip_dir; do
  mkdir -p "$(dirname "$dest")"
  if [ -f "$dest" ]; then
    echo "have   $dest"
  else
    echo "fetch  $dest"
    curl -fsSL --retry 3 --retry-delay 2 -A "$UA" -o "$dest" "$url"
  fi
  total=$((total + $(stat -c%s "$dest")))
done < /tmp/asset_list.tsv

echo "downloaded bytes: $total"

# Extract texture packs and drop the formats Unity does not use in this milestone.
while IFS=$'\t' read -r url dest unzip_dir; do
  [ "$unzip_dir" = "-" ] && continue
  mkdir -p "$unzip_dir"
  unzip -o -q "$dest" -d "$unzip_dir"
  # ambientCG archives nest their files one folder deep; flatten them into $unzip_dir
  find "$unzip_dir" -mindepth 2 -type f -exec mv -f {} "$unzip_dir"/ \;
  find "$unzip_dir" -mindepth 1 -type d -empty -delete
  rm -f "$dest"
  find "$unzip_dir" -type f ! -name '*_Color.jpg' ! -name '*_NormalGL.jpg' -delete
  echo "unpacked $unzip_dir"
done < /tmp/asset_list.tsv

# Unity's importer never finishes on this runner: importing one texture returns in ~70 ms with
# asTexture2D=null, the editor logs "Build asset version error" and "An infinite import loop has
# been detected" for the art folders. So the art lives outside Assets/ and the editor reads the
# JPEG bytes itself when it builds the materials.
if [ -d Assets/_Project/Art ]; then
  mkdir -p art
  mv Assets/_Project/Art/* art/
  rmdir Assets/_Project/Art
  echo "art relocated to art/ (outside Assets, nothing for Unity to import)"
fi

echo "asset fetch complete"
find Assets/_Project/Art -type f | wc -l
du -sh Assets/_Project/Art
