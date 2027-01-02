#!/bin/sh
# Checks ICD-033 and ICD-034: the Linux package in an empty container without a network, and the image proto-icd:latest.
# Each one opens the example, publishes it, and creates its documents.
# Usage: tests/check-linux.sh <ProtoIcd-linux-x64.tar.gz>
set -eu
package=$(realpath "$1")
cd "$(dirname "$0")/.."
work=$(mktemp -d)
name=proto-icd-check

clean() {
  docker rm -f $name > /dev/null 2>&1 || true
  rm -rf "$work"
}
trap clean EXIT
docker rm -f $name > /dev/null 2>&1 || true

# Usage: use <folder of the projects in the container>. The image has no curl, so a second container shares its network.
use() {
  for _ in $(seq 30); do
    docker exec $name true && ask /state > "$work/state" 2> /dev/null && break
    sleep 1
  done
  grep -q '"bufVersion":"1.76.0"' "$work/state" || { docker logs $name; exit 1; }
  revision=$(ask /project/open "{\"directory\":\"$1/town-bakery\"}" | grep -o '"revision":"[^"]*"')
  ask /project/publish "{\"version\":\"1.1.0\",$revision}" "X-Icd-Project: $1/town-bakery" > /dev/null
  ask /project/documents '{}' "X-Icd-Project: $1/town-bakery" > /dev/null
}

# Only a project with a change can be published.
project() {
  cp -r examples/town-bakery "$1/"
  printf '\n// Something is wrong in an oven.\nmessage OvenAlarm {\n  option (icd.v1.message) = {};\n\n  string text = 1;\n}\n' \
    >> "$1/town-bakery/proto/oven/v1/oven.proto"
}

ask() {
  docker run --rm --network container:$name buildpack-deps:noble-curl curl -fsS ${2:+-X POST -H 'Content-Type: application/json' -d "$2"} \
    ${3:+-H "$3"} "http://localhost:8080/api$1"
}

echo "The Linux package"
mkdir "$work/package"
tar -xzf "$package" -C "$work/package"
project "$work/package"
docker run -d --name $name --network none --user "$(id -u):$(id -g)" -e HOME=/tmp -v "$work/package:/work" buildpack-deps:noble-curl \
  /work/ProtoIcd/ProtoIcd --port 8080 --browser false > /dev/null
use /work
grep -q '"version": "1.1.0"' "$work/package/town-bakery/icd.json"
docker rm -f $name > /dev/null

echo "The image"
mkdir "$work/projects"
project "$work/projects"
docker run -d --name $name --network none --user "$(id -u):$(id -g)" -v "$work/projects:/projects" proto-icd:latest > /dev/null
use /projects
ask /projects | grep -q '"name":"Town Bakery"'
find "$work/projects" -name '*.pdf' -size +10k | grep -q . || { echo "There is no PDF file."; docker logs $name; exit 1; }
test "$(find "$work/projects" ! -user "$(id -u)" | wc -l)" = 0
echo "Both work."
