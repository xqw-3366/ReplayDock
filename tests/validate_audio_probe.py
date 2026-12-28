"""Independent decoder verification. FFmpeg is QA-only, never shipped by the app."""
import argparse
import array
import json
import math
import subprocess
from pathlib import Path

parser = argparse.ArgumentParser()
parser.add_argument('folder', type=Path)
parser.add_argument('--ffmpeg', required=True)
args = parser.parse_args()
rate = 48000
signals = {}
for name in ('gate-off', 'gate-on', 'half-volume'):
    path = args.folder / (name + '.mp4')
    result = subprocess.run([args.ffmpeg, '-v', 'error', '-i', str(path), '-vn', '-ac', '1', '-ar', str(rate), '-f', 'f32le', 'pipe:1'], capture_output=True, check=True)
    if result.stderr:
        raise RuntimeError(result.stderr.decode(errors='replace'))
    values = array.array('f', result.stdout)
    if len(values) < rate * 8:
        raise RuntimeError('Incomplete recording: ' + name)
    signals[name] = values
    video = subprocess.run([args.ffmpeg, '-v', 'error', '-i', str(path), '-f', 'null', '-'], capture_output=True, check=True)
    if video.stderr:
        raise RuntimeError(video.stderr.decode(errors='replace'))

def rms(name, start, end):
    values = signals[name][int(start * rate):int(end * rate)]
    return math.sqrt(sum(x * x for x in values) / len(values))

def difference(name, start, end):
    reference = rms('gate-off', start, end)
    if reference < .00001:
        raise RuntimeError('Reference tone missing')
    return 20 * math.log10(max(rms(name, start, end), 1e-12) / reference)

quiet = [difference('gate-on', a, b) for a, b in ((1.25, 2.15), (5.4, 6.3))]
loud = [difference('gate-on', a, b) for a, b in ((3.1, 4.1), (7.1, 8.1))]
half = [difference('half-volume', a, b) for a, b in ((3.1, 4.1), (7.1, 8.1))]
assert all(-23 < x < -12 for x in quiet), ('Quiet gate attenuation', quiet)
assert all(abs(x) < 1 for x in loud), ('Loud signal preservation', loud)
assert all(-7.5 < x < -4.5 for x in half), ('50 percent source volume', half)
report = dict(Passed=True, QuietAttenuationDb=quiet, LoudChangeDb=loud, HalfVolumeDb=half, DecodedFiles=3, Source='Owned window and synthetic process audio only; no microphone or device loopback')
(args.folder / 'validation.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
print(json.dumps(report, indent=2))
