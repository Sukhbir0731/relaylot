#!/usr/bin/env bash

set -euo pipefail

cd "$(dirname "$0")/.."

umask 077

cert_dir=".local/relaylot-certs"

if [[ -f .env.full &&
      -f .relaylot-demo-ca.crt &&
      -f "$cert_dir/engine.pfx" &&
      -f "$cert_dir/web.pfx" ]]; then
    echo "Local demo configuration already exists."
    exit 0
fi

if [[ -e .env.full ||
      -e .relaylot-demo-ca.crt ||
      -e "$cert_dir/engine.pfx" ||
      -e "$cert_dir/web.pfx" ]]; then
    echo "Partial demo configuration found."
    echo "Review the existing files before regenerating."
    exit 1
fi

mkdir -p "$cert_dir"

work_dir="$(mktemp -d "$cert_dir/work.XXXXXX")"

trap 'rm -rf "$work_dir"' EXIT

postgres_password="$(openssl rand -hex 24)"
demo_password="$(openssl rand -hex 12)"
jwt_signing_key="$(openssl rand -base64 32)"

export RELAYLOT_PFX_PASSWORD="$(openssl rand -hex 24)"

echo "Generating local certificate authority..."

MSYS2_ARG_CONV_EXCL='*' openssl req \
    -x509 \
    -newkey rsa:3072 \
    -nodes \
    -sha256 \
    -days 90 \
    -subj "/CN=RelayLot Local Demo CA" \
    -addext "basicConstraints=critical,CA:TRUE,pathlen:0" \
    -addext "keyUsage=critical,keyCertSign,cRLSign" \
    -keyout "$work_dir/ca.key" \
    -out "$work_dir/ca.crt"

cat > "$work_dir/engine.ext" <<'EOF'
basicConstraints=critical,CA:FALSE
keyUsage=critical,digitalSignature,keyEncipherment
extendedKeyUsage=serverAuth
subjectAltName=DNS:engine-a,DNS:engine-b,DNS:localhost
EOF

cat > "$work_dir/web.ext" <<'EOF'
basicConstraints=critical,CA:FALSE
keyUsage=critical,digitalSignature,keyEncipherment
extendedKeyUsage=serverAuth
subjectAltName=DNS:localhost,IP:127.0.0.1
EOF

create_certificate() {
    local name="$1"
    local subject="$2"

    MSYS2_ARG_CONV_EXCL='*' openssl req \
        -new \
        -newkey rsa:2048 \
        -nodes \
        -subj "$subject" \
        -keyout "$work_dir/$name.key" \
        -out "$work_dir/$name.csr"

    openssl x509 \
        -req \
        -in "$work_dir/$name.csr" \
        -CA "$work_dir/ca.crt" \
        -CAkey "$work_dir/ca.key" \
        -CAcreateserial \
        -days 30 \
        -sha256 \
        -extfile "$work_dir/$name.ext" \
        -out "$work_dir/$name.crt"

    openssl pkcs12 \
        -export \
        -out "$work_dir/$name.pfx" \
        -inkey "$work_dir/$name.key" \
        -in "$work_dir/$name.crt" \
        -certfile "$work_dir/ca.crt" \
        -passout env:RELAYLOT_PFX_PASSWORD
}

echo "Generating engine certificate..."
create_certificate engine "/CN=engine-a"

echo "Generating web certificate..."
create_certificate web "/CN=localhost"

cat > "$work_dir/demo.env" <<EOF
POSTGRES_PASSWORD=$postgres_password
DEMO_PASSWORD=$demo_password
JWT_SIGNING_KEY=$jwt_signing_key
PFX_PASSWORD=$RELAYLOT_PFX_PASSWORD
EOF

mv "$work_dir/engine.pfx" "$cert_dir/engine.pfx"
mv "$work_dir/web.pfx" "$cert_dir/web.pfx"
mv "$work_dir/ca.crt" .relaylot-demo-ca.crt
mv "$work_dir/demo.env" .env.full

# The PFX files are encrypted and must be readable by
# the non-root application user inside the containers.
chmod 644 "$cert_dir/engine.pfx" "$cert_dir/web.pfx"
chmod 644 .relaylot-demo-ca.crt
chmod 600 .env.full

unset RELAYLOT_PFX_PASSWORD

echo "Local deployment configuration generated."
echo "Credentials are stored in .env.full."
echo "Do not commit this file."