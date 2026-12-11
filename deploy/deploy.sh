#!/usr/bin/env bash
set -euo pipefail
: "${REGISTRY:?Define REGISTRY}" "${TAG:?Define TAG}"

cd /opt/sauru
region=${AWS_REGION:-us-east-1}
param() {
  aws ssm get-parameter --region "$region" --name "/sauru/prod/$1" \
    --with-decryption --query Parameter.Value --output text
}

for key in DB_HOST DB_NAME DB_USER DB_PASSWORD JWT_KEY MANAGER_PASSWORD; do
  value=$(param "$key")
  export "$key=$value"
done

compose=(docker compose --env-file /dev/null -f docker-compose.prod.yml -f docker-compose.api.yml)
aws ecr get-login-password --region "$region" \
  | docker login --username AWS --password-stdin "$REGISTRY"

"${compose[@]}" pull
"${compose[@]}" up -d --remove-orphans --wait --wait-timeout 180
echo "Deploy OK: $TAG"
