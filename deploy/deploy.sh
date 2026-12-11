#!/bin/bash
set -euo pipefail
cd /opt/sauru
REGION=us-east-1

param() {
  aws ssm get-parameter --region "$REGION" --name "/sauru/prod/$1" \
    --with-decryption --query Parameter.Value --output text
}

cat > .env <<ENV
REGISTRY=$REGISTRY
TAG=$TAG
DB_HOST=$(param DB_HOST)
DB_NAME=$(param DB_NAME)
DB_USER=$(param DB_USER)
DB_PASSWORD=$(param DB_PASSWORD)
ENV
chmod 600 .env

FILES="-f docker-compose.prod.yml"
if [ "$HAS_API" = "1" ]; then FILES="$FILES -f docker-compose.api.yml"; fi

aws ecr get-login-password --region "$REGION" \
  | docker login --username AWS --password-stdin "$REGISTRY"

docker compose $FILES pull
docker compose $FILES up -d --remove-orphans
docker image prune -af || true
echo "Deploy OK: $TAG (api=$HAS_API)"