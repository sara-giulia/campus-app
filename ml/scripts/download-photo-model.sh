#!/usr/bin/env bash
# Downloads the image part of CLIP ViT-B/32 (OpenAI, MIT license), exported to ONNX with 8-bit weights,
# into ml/models/photo-category/. The API needs only this file (~89 MB) for the category from a photo;
# it is too big for git, so the Dockerfile, the CI and every developer run this script once.
# With --with-text it also downloads the text part and the tokenizer (~255 MB more), which only
# `dotnet run --project ml/CampusMarket.ML.Training -- --photo-prompts` and the ML tests of the prompts need.
# The revision is pinned and every file is checked against its SHA-256. Files already there and correct are skipped.
#
# Usage (from anywhere, Git Bash on Windows works too): ml/scripts/download-photo-model.sh [--with-text] [target-folder]
set -euo pipefail

WITH_TEXT=false
if [[ "${1:-}" == "--with-text" ]]; then
  WITH_TEXT=true
  shift
fi

REVISION=6b7c523703ae26e39be4b03774966f8571c7f523
BASE="https://huggingface.co/Xenova/clip-vit-base-patch32/resolve/$REVISION"
TARGET="${1:-$(cd "$(dirname "$0")/.." && pwd)/models/photo-category}"

FILES=(
  "onnx/vision_model_int8.onnx vision_model_int8.onnx 0ab0c1b3ace708e539633af1744d5a95247fe4e14d3e08ff197ef82a6cb9bd93"
)
if [[ "$WITH_TEXT" == true ]]; then
  FILES+=(
    "onnx/text_model.onnx text_model.onnx 3f6571f5bad13a97c469c1622e1cfc4d9aef78b79fdbfcff804ca357bfada8cc"
    "vocab.json vocab.json 5047b556ce86ccaf6aa22b3ffccfc52d391ea4accdab9c2f2407da5b742d4363"
    "merges.txt merges.txt 9fd691f7c8039210e0fced15865466c65820d09b63988b0174bfe25de299051a"
  )
fi

mkdir -p "$TARGET"
for entry in "${FILES[@]}"; do
  read -r source name sha <<< "$entry"
  file="$TARGET/$name"
  if [[ -f "$file" ]] && echo "$sha  $file" | sha256sum --check --status; then
    echo "ok        $name"
    continue
  fi
  echo "download  $name"
  curl --proto "=https" --proto-redir "=https" -fsSL --retry 3 -o "$file.part" "$BASE/$source"
  if ! echo "$sha  $file.part" | sha256sum --check --status; then
    rm -f "$file.part"
    echo "SHA-256 of $name does not match, nothing was kept" >&2
    exit 1
  fi
  mv "$file.part" "$file"
done
