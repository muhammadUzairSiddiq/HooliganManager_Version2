"""Independently inspect the compact APK. This does not run the game on a device."""
from pathlib import Path
from datetime import datetime, timezone
import hashlib
import os
import subprocess
import zipfile

root = Path(__file__).resolve().parents[2]
apk = root / 'Artifacts/Builds/Hooligan-Core-Android.apk'
out = root / 'Artifacts/Recovery'
android = Path(r'C:\Users\User\Desktop\D drive Data\Unity Game Engine\6000.0.80f1\Editor\Data\PlaybackEngines\AndroidPlayer')
build_tools = android / 'SDK/build-tools/36.0.0'
rows = []

def check(ok, message):
    rows.append(('PASS ' if ok else 'FAIL ') + message)

def run(args, env=None):
    result = subprocess.run([str(arg) for arg in args], cwd=root, env=env, capture_output=True, text=True)
    return result.returncode, result.stdout + result.stderr

if not apk.is_file():
    raise SystemExit('Compact APK has not been built.')

size = apk.stat().st_size
check(size <= 150_000_000, f'150 MB target: {size:,} bytes ({size/1_000_000:.2f} MB)')
with zipfile.ZipFile(apk) as archive:
    check(archive.testzip() is None, 'All ZIP entries pass CRC verification')
    names = archive.namelist()
    check('lib/arm64-v8a/libil2cpp.so' in names, 'ARM64 IL2CPP runtime is packaged')
    check('AndroidManifest.xml' in names and any(name.endswith('.dex') for name in names), 'Android manifest and executable DEX are packaged')

code, badging = run([build_tools / 'aapt.exe', 'dump', 'badging', apk])
check(code == 0 and 'launchable-activity:' in badging, 'Android launch activity and package metadata are readable')
(out / 'compact-apk-badging.txt').write_text(badging, encoding='utf-8')
environment = os.environ.copy()
environment['JAVA_HOME'] = str(android / 'OpenJDK')
environment['PATH'] = str(android / 'OpenJDK/bin') + os.pathsep + environment.get('PATH', '')
code, signature = run([android / 'OpenJDK/bin/java.exe', '-jar', build_tools / 'lib/apksigner.jar', 'verify', '--verbose', apk], environment)
check(code == 0, 'APK signing verification succeeds')
(out / 'compact-apk-signature.txt').write_text(signature, encoding='utf-8')
rows.append('SHA256 ' + hashlib.sha256(apk.read_bytes()).hexdigest())
for report in ['new-character-checks.txt', 'police-intervention-checks.txt', 'rules-checks.txt']:
    text = (out / report).read_text(encoding='utf-8-sig')
    result = next((line for line in reversed(text.splitlines()) if line.startswith('RESULT ')), '')
    check(bool(result) and '0 failed' in result, report + ': ' + result)
text = (root / 'Artifacts/CityQA/rts-controls-playtest.txt').read_text(encoding='utf-8-sig')
check('RESULT ' in text and '0 failed' in text and '\nFAIL ' not in text, 'Completed broader native RTS regression passes')
rows.append('UTC ' + datetime.now(timezone.utc).isoformat())
rows.append('Physical device execution: not performed. Signature/packaging checks are not device validation.')
passed = sum(line.startswith('PASS ') for line in rows)
failed = sum(line.startswith('FAIL ') for line in rows)
rows.append(f'RESULT {passed} passed, {failed} failed')
(out / 'compact-apk-verification.txt').write_text('\n'.join(rows) + '\n', encoding='utf-8')
print('\n'.join(rows))
raise SystemExit(1 if failed else 0)
