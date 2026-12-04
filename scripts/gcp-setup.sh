#!/usr/bin/env bash
# Aprovisionamiento inicial (idempotente) de la infraestructura GCP para G3AspNet:
# - Artifact Registry (con política de limpieza)
# - Cloud Storage bucket para avatares (acceso uniforme, sin acceso público)
# - Cloud SQL PostgreSQL 16 (con backups automáticos y usuario dedicado)
# - Secret Manager para la cadena de conexión
# - Service Account de runtime con mínimo privilegio y permisos para Cloud Build
#
# Uso:
#   ./scripts/gcp-setup.sh
#   PROJECT_ID=mi-proyecto REGION=europe-southwest1 ./scripts/gcp-setup.sh

set -euo pipefail

PROJECT_ID="${PROJECT_ID:-$(gcloud config get-value project 2>/dev/null)}"
REGION="${REGION:-europe-southwest1}"
SERVICE_NAME="${SERVICE_NAME:-g3-aspnet}"
AR_REPO="${AR_REPO:-g3-aspnet}"
CLOUDSQL_INSTANCE="${CLOUDSQL_INSTANCE:-g3-aspnet-pg}"
CLOUDSQL_TIER="${CLOUDSQL_TIER:-db-f1-micro}"
DB_NAME="${DB_NAME:-g3_aspnet}"
DB_USER="${DB_USER:-g3_app}"
DB_SECRET="${DB_SECRET:-g3-aspnet-db-connection}"
DEMO_SECRET="${DEMO_SECRET:-g3-aspnet-demo-password}"
AVATARS_BUCKET="${AVATARS_BUCKET:-${PROJECT_ID}-g3-avatars}"
RUNTIME_SA_NAME="${RUNTIME_SA_NAME:-g3-aspnet-run}"

if [[ -z "${PROJECT_ID}" || "${PROJECT_ID}" == "(unset)" ]]; then
  echo "Error: define PROJECT_ID o configura gcloud con 'gcloud config set project <ID>'." >&2
  exit 1
fi

RUNTIME_SA_EMAIL="${RUNTIME_SA_NAME}@${PROJECT_ID}.iam.gserviceaccount.com"
PROJECT_NUMBER="$(gcloud projects describe "${PROJECT_ID}" --format='value(projectNumber)')"
CLOUDBUILD_SA="${PROJECT_NUMBER}@cloudbuild.gserviceaccount.com"
COMPUTE_SA="${PROJECT_NUMBER}-compute@developer.gserviceaccount.com"

echo "==> Proyecto: ${PROJECT_ID} (${PROJECT_NUMBER}) | Región: ${REGION}"

echo "==> 1/7 Habilitando APIs necesarias..."
gcloud services enable \
  artifactregistry.googleapis.com \
  cloudbuild.googleapis.com \
  run.googleapis.com \
  secretmanager.googleapis.com \
  sqladmin.googleapis.com \
  storage.googleapis.com \
  --project="${PROJECT_ID}"

echo "==> 2/7 Configurando Artifact Registry (${AR_REPO})..."
if ! gcloud artifacts repositories describe "${AR_REPO}" \
  --location="${REGION}" \
  --project="${PROJECT_ID}" >/dev/null 2>&1; then
  gcloud artifacts repositories create "${AR_REPO}" \
    --repository-format=docker \
    --location="${REGION}" \
    --description="Imágenes Docker de G3AspNet" \
    --project="${PROJECT_ID}"
fi

CLEANUP_POLICY_FILE="$(mktemp)"
trap 'rm -f "${CLEANUP_POLICY_FILE}"' EXIT
cat > "${CLEANUP_POLICY_FILE}" <<'EOF'
[
  {
    "name": "delete-untagged",
    "action": {"type": "Delete"},
    "condition": {"tagState": "UNTAGGED", "olderThan": "604800s"}
  },
  {
    "name": "keep-recent-versions",
    "action": {"type": "Keep"},
    "mostRecentVersions": {"keepCount": 5}
  }
]
EOF
gcloud artifacts repositories set-cleanup-policies "${AR_REPO}" \
  --location="${REGION}" \
  --policy="${CLEANUP_POLICY_FILE}" \
  --project="${PROJECT_ID}"

echo "==> 3/7 Configurando bucket de Cloud Storage (${AVATARS_BUCKET})..."
if ! gcloud storage buckets describe "gs://${AVATARS_BUCKET}" \
  --project="${PROJECT_ID}" >/dev/null 2>&1; then
  gcloud storage buckets create "gs://${AVATARS_BUCKET}" \
    --location="${REGION}" \
    --uniform-bucket-level-access \
    --public-access-prevention \
    --project="${PROJECT_ID}"
fi

echo "==> 4/7 Configurando Cloud SQL PostgreSQL 16 (${CLOUDSQL_INSTANCE})..."
if ! gcloud sql instances describe "${CLOUDSQL_INSTANCE}" \
  --project="${PROJECT_ID}" >/dev/null 2>&1; then
  gcloud sql instances create "${CLOUDSQL_INSTANCE}" \
    --database-version=POSTGRES_16 \
    --tier="${CLOUDSQL_TIER}" \
    --region="${REGION}" \
    --storage-type=SSD \
    --storage-size=10GB \
    --storage-auto-increase \
    --backup-start-time=03:00 \
    --edition=ENTERPRISE \
    --project="${PROJECT_ID}"
fi

if ! gcloud sql databases describe "${DB_NAME}" \
  --instance="${CLOUDSQL_INSTANCE}" \
  --project="${PROJECT_ID}" >/dev/null 2>&1; then
  gcloud sql databases create "${DB_NAME}" \
    --instance="${CLOUDSQL_INSTANCE}" \
    --project="${PROJECT_ID}"
fi

echo "==> 5/7 Configurando usuario de BD y secreto en Secret Manager (${DB_SECRET})..."
if ! gcloud secrets describe "${DB_SECRET}" --project="${PROJECT_ID}" >/dev/null 2>&1; then
  DB_PASSWORD="$(openssl rand -base64 32 | tr -dc 'A-Za-z0-9' | head -c 32)"

  if gcloud sql users list --instance="${CLOUDSQL_INSTANCE}" --project="${PROJECT_ID}" \
    --format='value(name)' | grep -Fxq "${DB_USER}"; then
    gcloud sql users set-password "${DB_USER}" \
      --instance="${CLOUDSQL_INSTANCE}" \
      --password="${DB_PASSWORD}" \
      --project="${PROJECT_ID}"
  else
    gcloud sql users create "${DB_USER}" \
      --instance="${CLOUDSQL_INSTANCE}" \
      --password="${DB_PASSWORD}" \
      --project="${PROJECT_ID}"
  fi

  CONN_STRING="Host=/cloudsql/${PROJECT_ID}:${REGION}:${CLOUDSQL_INSTANCE};Database=${DB_NAME};Username=${DB_USER};Password=${DB_PASSWORD}"
  gcloud secrets create "${DB_SECRET}" \
    --replication-policy=automatic \
    --project="${PROJECT_ID}"
  printf '%s' "${CONN_STRING}" | gcloud secrets versions add "${DB_SECRET}" \
    --data-file=- \
    --project="${PROJECT_ID}"
  unset DB_PASSWORD CONN_STRING
else
  echo "    El secreto '${DB_SECRET}' ya existe; se conserva sin sobrescribir la contraseña."
fi

if ! gcloud secrets describe "${DEMO_SECRET}" --project="${PROJECT_ID}" >/dev/null 2>&1; then
  DEMO_PASSWORD_VALUE="${DEMO_PASSWORD:-Taller$(openssl rand -base64 12 | tr -dc 'A-Za-z0-9' | head -c 10)9!}"
  gcloud secrets create "${DEMO_SECRET}" \
    --replication-policy=automatic \
    --project="${PROJECT_ID}"
  printf '%s' "${DEMO_PASSWORD_VALUE}" | gcloud secrets versions add "${DEMO_SECRET}" \
    --data-file=- \
    --project="${PROJECT_ID}"
  unset DEMO_PASSWORD_VALUE
else
  echo "    El secreto '${DEMO_SECRET}' ya existe; se conserva sin sobrescribir la contraseña demo."
fi

echo "==> 6/7 Creando Service Account de runtime (${RUNTIME_SA_EMAIL}) con mínimo privilegio..."
if ! gcloud iam service-accounts describe "${RUNTIME_SA_EMAIL}" \
  --project="${PROJECT_ID}" >/dev/null 2>&1; then
  gcloud iam service-accounts create "${RUNTIME_SA_NAME}" \
    --display-name="G3AspNet Cloud Run runtime" \
    --project="${PROJECT_ID}"
fi

gcloud projects add-iam-policy-binding "${PROJECT_ID}" \
  --member="serviceAccount:${RUNTIME_SA_EMAIL}" \
  --role="roles/cloudsql.client" \
  --condition=None >/dev/null

gcloud storage buckets add-iam-policy-binding "gs://${AVATARS_BUCKET}" \
  --member="serviceAccount:${RUNTIME_SA_EMAIL}" \
  --role="roles/storage.objectUser" >/dev/null

gcloud secrets add-iam-policy-binding "${DB_SECRET}" \
  --member="serviceAccount:${RUNTIME_SA_EMAIL}" \
  --role="roles/secretmanager.secretAccessor" \
  --project="${PROJECT_ID}" >/dev/null

gcloud secrets add-iam-policy-binding "${DEMO_SECRET}" \
  --member="serviceAccount:${RUNTIME_SA_EMAIL}" \
  --role="roles/secretmanager.secretAccessor" \
  --project="${PROJECT_ID}" >/dev/null

echo "==> 7/7 Concediendo permisos de despliegue a Cloud Build..."
for BUILD_SA in "${CLOUDBUILD_SA}" "${COMPUTE_SA}"; do
  gcloud projects add-iam-policy-binding "${PROJECT_ID}" \
    --member="serviceAccount:${BUILD_SA}" \
    --role="roles/run.admin" \
    --condition=None >/dev/null || true

  gcloud projects add-iam-policy-binding "${PROJECT_ID}" \
    --member="serviceAccount:${BUILD_SA}" \
    --role="roles/artifactregistry.writer" \
    --condition=None >/dev/null || true

  gcloud iam service-accounts add-iam-policy-binding "${RUNTIME_SA_EMAIL}" \
    --member="serviceAccount:${BUILD_SA}" \
    --role="roles/iam.serviceAccountUser" \
    --project="${PROJECT_ID}" >/dev/null || true

  gcloud secrets add-iam-policy-binding "${DEMO_SECRET}" \
    --member="serviceAccount:${BUILD_SA}" \
    --role="roles/secretmanager.viewer" \
    --project="${PROJECT_ID}" >/dev/null || true
done

if gcloud run services describe "${SERVICE_NAME}" --region="${REGION}" --project="${PROJECT_ID}" >/dev/null 2>&1; then
  echo "==> Vinculando secreto de datos demo al servicio Cloud Run existente (${SERVICE_NAME})..."
  gcloud run services update "${SERVICE_NAME}" \
    --region="${REGION}" \
    --project="${PROJECT_ID}" \
    --update-secrets="SeedData__Password=${DEMO_SECRET}:latest" \
    --update-env-vars="SeedData__Enabled=true,SeedData__Profile=Production"
fi

echo ""
echo "Infraestructura lista. Despliega la aplicación con:"
echo "  gcloud builds submit --config cloudbuild.yaml ."
echo ""
echo "Para consultar la contraseña de las cuentas demo de producción:"
echo "  gcloud secrets versions access latest --secret=${DEMO_SECRET} --project=${PROJECT_ID}"
