"""M4 audio staging: third-party crowd recordings -> game clips (local only, like the CharacterLab inputs).

Reads the originals in third_party/m4 (never changed), writes Ogg Vorbis clips to
game/Assets/HadafLocal/Audio/Resources/HadafAudio/ (git-ignored). Every clip is loudness-normalised
(EBU R128); loops get a seamless crossfaded seam; one-shots get a fade-out.

  Gregor Quendel, Free Crowd Cheering Sounds (CC BY 4.0, credit required)
  drums-supporters_footballgame.wav, dyeshurun__indoor-soccer-crowd.wav (supplied by the user, licences
  confirmed by the user on 2026-12-15)
  Not used: club-atletico-belgrano-cab-hinchada.wav (a real club's chant: the project shows no real clubs),
  top-of-hill-overlooking-soccer-game.wav (distant and quiet, with a steady hum: not a stadium sound).

Usage: python -I tools/unity/m4_stage_audio.py   (needs ffmpeg on PATH and numpy)
"""
import os, subprocess, sys, wave, tempfile
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SRC = os.path.join(ROOT, "third_party", "m4")
Q = os.path.join(SRC, "gregor-quendel-crowd", "original", "Gregor Quendel - Free Crowd Cheering Sounds - MP3")
OUT = os.path.join(ROOT, "game", "Assets", "HadafLocal", "Audio", "Resources", "HadafAudio")

def q(n): return os.path.join(Q, f"Gregor Quendel - Crowd Cheering Sounds - {n}.mp3")

# name: (source, start s, length s, loop?, target LUFS)
CLIPS = {
    "crowd_bed":     (q("10 - Ambience"), 0.5, 32.0, True, -18.0),                       # the stadium's steady murmur
    "crowd_mid":     (q("09 - Ambience and cheering"), 0.5, 36.0, True, -17.0),          # livelier, some shouts
    "crowd_rhythm":  (q("08 - Rhythmic cheering"), 0.5, 16.5, True, -16.0),             # chanting when the play nears goal
    "crowd_dense":   (os.path.join(SRC, "dyeshurun__indoor-soccer-crowd.wav"), 0.5, 35.0, True, -18.0),
    "drums":         (os.path.join(SRC, "drums-supporters_footballgame.wav"), 0.3, 35.0, True, -19.0),
    "cheer_goal":    (q("03 - Strong cheering - I"), 0.0, 24.5, False, -12.0),           # the goal roar
    "cheer_goal2":   (q("01 - Strong cheering and strong rhythmic cheering"), 0.0, 20.0, False, -13.0),
    "reaction":      (q("05 - Soft cheering - I"), 0.0, 6.0, False, -15.0),              # a save, a shot wide
}
XFADE = 3.0
SR = 48000

def decode(src, start, length):
    """ffmpeg -> float32 stereo at 48 kHz."""
    cmd = ["ffmpeg", "-hide_banner", "-loglevel", "error", "-ss", str(start), "-t", str(length + XFADE), "-i", src,
           "-ac", "2", "-ar", str(SR), "-f", "f32le", "-"]
    raw = subprocess.run(cmd, check=True, capture_output=True).stdout
    return np.frombuffer(raw, dtype=np.float32).reshape(-1, 2).copy()

def loop(x, length):
    """Seamless loop of `length` s: the last XFADE s are crossfaded (equal power) into the start."""
    n, f = int(length * SR), int(XFADE * SR)
    body = x[:n].copy(); tail = x[n:n + f]
    t = np.linspace(0, 1, len(tail))[:, None]
    body[:len(tail)] = body[:len(tail)] * np.sin(t * np.pi / 2) + tail * np.cos(t * np.pi / 2)
    return body

def oneshot(x, length):
    n = int(length * SR); y = x[:n].copy()
    f = int(2.5 * SR); y[-f:] *= np.linspace(1, 0, f)[:, None] ** 2                          # fade out
    g = int(0.01 * SR); y[:g] *= np.linspace(0, 1, g)[:, None]                               # no click at the start
    return y

def write_ogg(y, path, lufs):
    tmp = tempfile.NamedTemporaryFile(suffix=".wav", delete=False); tmp.close()
    pcm = (np.clip(y, -1, 1) * 32767).astype("<i2")
    with wave.open(tmp.name, "wb") as w:
        w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR); w.writeframes(pcm.tobytes())
    # Linear loudness normalisation (no dynamic processing): the clip keeps its shape.
    subprocess.run(["ffmpeg", "-hide_banner", "-loglevel", "error", "-y", "-i", tmp.name,
                    "-af", f"loudnorm=I={lufs}:TP=-1.5:LRA=20:linear=true", "-ar", str(SR),
                    "-c:a", "libvorbis", "-q:a", "6", path], check=True)
    os.remove(tmp.name)

def main():
    os.makedirs(OUT, exist_ok=True)
    for name, (src, start, length, is_loop, lufs) in CLIPS.items():
        if not os.path.exists(src): sys.exit(f"missing source: {src}")
        x = decode(src, start, length)
        y = loop(x, length) if is_loop else oneshot(x, length)
        path = os.path.join(OUT, name + ".ogg")
        write_ogg(y, path, lufs)
        print(f"HADAF_AUDIO {name}: {len(y) / SR:.1f} s loop={is_loop} lufs={lufs} <- {os.path.basename(src)}")

if __name__ == "__main__":
    main()
