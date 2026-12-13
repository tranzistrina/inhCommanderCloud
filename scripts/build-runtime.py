from pathlib import Path
import zipfile

root = Path(__file__).resolve().parents[1]
agent = root / 'agent'
assert (agent / 'node_modules/@modelcontextprotocol/sdk/package.json').is_file(), 'Run npm ci in agent/ first'
assert (agent / 'node_modules/@wonderwhy-er/desktop-commander/dist/index.js').is_file()
output = root / 'build/agent-runtime.zip'
with zipfile.ZipFile(output, 'w', zipfile.ZIP_DEFLATED, compresslevel=5) as archive:
    for path in agent.rglob('*'):
        if path.is_file() and 'engine-state' not in path.relative_to(agent).parts:
            archive.write(path, path.relative_to(agent).as_posix())
with zipfile.ZipFile(output) as archive:
    assert archive.testzip() is None
print(f'Runtime archive ready: {output.stat().st_size} bytes')
