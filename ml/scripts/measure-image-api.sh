#!/usr/bin/env bash
# Measures Cloudflare Workers AI (FLUX.1 [schnell]) on the 10 demo listings of docs/ml/ai-illustration.md:
# HTTP status, time and size of each picture, saved in the given folder so they can be looked at.
# The prompts are the ones the word list (IllustrationPrompt.Simple) makes for those listings.
#
#   CLOUDFLARE_ACCOUNT_ID=... CLOUDFLARE_API_TOKEN=... ml/scripts/measure-image-api.sh /tmp/cf-images
#
# Each picture uses about 58 of the 10,000 free neurons of a day. Needs curl and python.
set -euo pipefail

out="${1:?usage: measure-image-api.sh <output folder>}"
: "${CLOUDFLARE_ACCOUNT_ID:?set CLOUDFLARE_ACCOUNT_ID}"
: "${CLOUDFLARE_API_TOKEN:?set CLOUDFLARE_API_TOKEN}"
mkdir -p "$out"

style="plain light background, soft colors, centered, no text, no letters, no logos, no watermark"
url="https://api.cloudflare.com/client/v4/accounts/${CLOUDFLARE_ACCOUNT_ID}/ai/run/@cf/black-forest-labs/flux-1-schnell"

i=0
while IFS='|' read -r name subject; do
  i=$((i + 1))
  body=$(python -c 'import json,sys; print(json.dumps({"prompt": sys.argv[1], "steps": 4}))' \
    "simple flat cartoon illustration of ${subject}, ${style}")
  result=$(curl -s -o "$out/$i-$name.json" -w "%{http_code} %{time_total}" --max-time 120 \
    -H "Authorization: Bearer ${CLOUDFLARE_API_TOKEN}" -H "Content-Type: application/json" -d "$body" "$url")
  size=$(python -c '
import base64, json, sys
data = json.load(open(sys.argv[1]))
image = base64.b64decode((data.get("result") or {}).get("image") or "")
open(sys.argv[2], "wb").write(image)
print(len(image))' "$out/$i-$name.json" "$out/$i-$name.jpg" 2>/dev/null || echo 0)
  echo "$i|$name|$subject|$result|$size" | tee -a "$out/results.txt"
done <<'LIST'
chimie|a chemistry textbook
notite|handwritten math notes
laptop|a laptop
casti|wireless headphones
tastatura|a mechanical keyboard
calculator|a scientific calculator
multimetru|a digital multimeter
bicicleta|a red mountain bike
scaun|an ergonomic chair
pisica|a cat
LIST
