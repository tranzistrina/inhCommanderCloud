#!/usr/bin/env bash
set -euo pipefail
umask 077

fail() { printf 'inhCommander: %s\n' "$*" >&2; exit 1; }
[[ $(uname -s) == Linux ]] || fail 'This installer is for Linux.'
for tool in curl tar xz sha256sum systemctl; do command -v "$tool" >/dev/null || fail "Required command missing: $tool"; done
[[ $(uname -m) == x86_64 || $(uname -m) == aarch64 || $(uname -m) == arm64 ]] || fail 'Supported architectures: x86_64 and ARM64.'

if [[ $(id -u) == 0 ]]; then
 install_root=/opt/inhcommander-client
 unit_dir=/etc/systemd/system
 service_scope=system
else
 install_root="${XDG_DATA_HOME:-$HOME/.local/share}/inhcommander"
 unit_dir="${XDG_CONFIG_HOME:-$HOME/.config}/systemd/user"
 service_scope=user
 export XDG_RUNTIME_DIR="${XDG_RUNTIME_DIR:-/run/user/$(id -u)}"
 export DBUS_SESSION_BUS_ADDRESS="${DBUS_SESSION_BUS_ADDRESS:-unix:path=$XDG_RUNTIME_DIR/bus}"
 systemctl --user show-environment >/dev/null 2>&1 || fail 'No user systemd session. Run from a normal Linux login session, or install as root for a system service.'
fi
[[ "$install_root" != *$'\n'* && "$install_root" != *'"'* && "$install_root" != *'%'* ]] || fail 'Unsupported installation path.'
work_dir=$(mktemp -d)
trap 'rm -rf -- "$work_dir"' EXIT

if [[ $# == 2 && $1 == --key-file ]]; then
 [[ -f $2 ]] || fail 'Connection-key file not found.'
 cp -- "$2" "$work_dir/connection.key"
elif [[ $# == 0 ]]; then
 [[ -r /dev/tty ]] || fail 'Use an interactive terminal or --key-file /path/to/private-key-file.'
 printf 'Create a Linux key at https://inhcommander-cloud-inh.tranzistrina.chatgpt.site/#keys\nPaste connection key (hidden): ' >/dev/tty
 IFS= read -rs connection_key </dev/tty
 printf '\n' >/dev/tty
 [[ $connection_key == inhc1_* ]] || fail 'Expected an inhc1_ connection key from the website.'
 printf '%s' "$connection_key" > "$work_dir/connection.key"
 unset connection_key
else
 fail 'Usage: bash install-linux.sh [--key-file /path/to/private-key-file]'
fi
chmod 600 "$work_dir/connection.key"
mkdir -p "$install_root" "$unit_dir"
chmod 700 "$install_root"

node_executable=$(command -v node || true)
if [[ -z $node_executable ]] || ! "$node_executable" -e 'if(Number(process.versions.node.split(".")[0])<22)process.exit(1)' || ! command -v npm >/dev/null; then
 architecture=x64
 [[ $(uname -m) == aarch64 || $(uname -m) == arm64 ]] && architecture=arm64
 curl --fail --silent --show-error --location --proto '=https' --tlsv1.2 https://nodejs.org/dist/latest-v22.x/SHASUMS256.txt -o "$work_dir/SHASUMS256.txt"
 checksum_line=$(awk -v suffix="-linux-$architecture.tar.xz" 'index($2,suffix) && $2 ~ /^node-v22\./ {print; exit}' "$work_dir/SHASUMS256.txt")
 [[ -n $checksum_line ]] || fail 'Official Node.js build not found.'
 read -r expected_hash archive_name <<< "$checksum_line"
 [[ $archive_name =~ ^node-v22\.[0-9]+\.[0-9]+-linux-(x64|arm64)\.tar\.xz$ && $expected_hash =~ ^[a-f0-9]{64}$ ]] || fail 'Invalid official Node.js manifest.'
 node_version=${archive_name#node-}; node_version=${node_version%-linux-*}
 printf 'Installing Node.js %s locally...\n' "$node_version"
 curl --fail --silent --show-error --location --proto '=https' --tlsv1.2 "https://nodejs.org/dist/$node_version/$archive_name" -o "$work_dir/$archive_name"
 (cd "$work_dir"; printf '%s  %s\n' "$expected_hash" "$archive_name" | sha256sum --check --status)
 mkdir -p "$install_root/node"
 tar -xJf "$work_dir/$archive_name" --strip-components=1 -C "$install_root/node"
 node_executable="$install_root/node/bin/node"
fi
export PATH="$(dirname "$node_executable"):$PATH"

"$node_executable" --input-type=module - "$work_dir/connection.key" "$install_root" <<'NODE'
import fs from 'node:fs';import path from 'node:path';
const [file,root]=process.argv.slice(2);const text=fs.readFileSync(file,'utf8').trim();
if(!text.startsWith('inhc1_')||text.length>4096)throw Error('Invalid connection key');
let config,url;
try{config=JSON.parse(Buffer.from(text.slice(6),'base64url').toString('utf8'));url=new URL(config.serverUrl);if(url.protocol!=='https:'||url.username||url.password||url.pathname!=='/'||url.search||url.hash||!/^[a-zA-Z0-9_-]{1,80}$/.test(config.deviceId)||!/^[a-f0-9]{64}$/.test(config.token))throw Error();}catch{console.error('Invalid connection key. Create a new key on the website.');process.exit(1);}
for(const name of ['agent.key','agent.json']){const p=path.join(root,name);if(fs.existsSync(p))fs.copyFileSync(p,p+'.before-install');}
fs.writeFileSync(path.join(root,'agent.key'),config.token+'\n',{mode:0o600});fs.chmodSync(path.join(root,'agent.key'),0o600);
fs.writeFileSync(path.join(root,'agent.json'),JSON.stringify({serverUrl:url.origin,deviceId:config.deviceId,tokenFile:path.join(root,'agent.key')}),{mode:0o600});fs.chmodSync(path.join(root,'agent.json'),0o600);
console.log('Device:',config.deviceId);
NODE

source_root=https://raw.githubusercontent.com/tranzistrina/inhCommanderCloud/v1.3.2/agent
for name in agent.mjs engine.mjs prepare-engine.mjs package.json package-lock.json; do
 curl --fail --silent --show-error --location --proto '=https' --tlsv1.2 "$source_root/$name" -o "$work_dir/$name"
done
if [[ $service_scope == user ]]; then
 systemctl --user stop inhcommander-agent.service 2>/dev/null || true
else
 systemctl stop inhcommander-agent.service 2>/dev/null || true
fi
for name in agent.mjs engine.mjs prepare-engine.mjs package.json package-lock.json; do cp "$work_dir/$name" "$install_root/$name"; done
cd "$install_root"
npm ci --ignore-scripts --omit=dev --no-audit --no-fund
"$node_executable" prepare-engine.mjs
cat > "$unit_dir/inhcommander-agent.service" <<UNIT
[Unit]
Description=inhCommander private Linux agent
After=network-online.target
Wants=network-online.target
[Service]
WorkingDirectory=$install_root
ExecStart="$node_executable" "$install_root/agent.mjs" "$install_root/agent.json"
Restart=always
RestartSec=5
Environment="PATH=$(dirname "$node_executable"):/usr/local/bin:/usr/bin:/bin"
Environment="HOME=$HOME"
Environment="INH_COMMANDER_CONFIG_DIR=$install_root/engine-state"
UMask=0077
KillMode=control-group
[Install]
UNIT
if [[ $service_scope == user ]]; then
 printf 'WantedBy=default.target\n' >> "$unit_dir/inhcommander-agent.service"
 systemctl --user daemon-reload
 systemctl --user enable --now inhcommander-agent.service
 systemctl --user is-active inhcommander-agent.service
 printf 'Installed. Agent starts at login. To keep it running after logout: sudo loginctl enable-linger %s\n' "$(id -un)"
else
 printf 'WantedBy=multi-user.target\n' >> "$unit_dir/inhcommander-agent.service"
 systemctl daemon-reload
 systemctl enable --now inhcommander-agent.service
 systemctl is-active inhcommander-agent.service
 printf 'Installed as root. System service starts at boot.\n'
fi
