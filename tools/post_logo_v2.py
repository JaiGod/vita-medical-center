# Finishes the JaKing Studios logo: adds bloom and a soft vignette to every rendered frame, writes the soundtrack, and encodes one MP4 with sound.
# usage: blender -b --factory-startup --python post_logo.py -- <logo folder>
import bpy, os, sys, wave, math
import numpy as np
D = sys.argv[sys.argv.index("--") + 1]
FR = os.path.join(D, "frames_v2"); BL = os.path.join(D, "frames_bloom_v2"); os.makedirs(BL, exist_ok=True)
FPS = 30; END = 240; SR = 44100
status = []

# ---------------------------------------------------------------- soundtrack
def env(t, a, d):                      # attack then exponential decay
    return np.clip(t / a, 0, 1) * np.exp(-np.maximum(t - a, 0) / d)
def at(sig, start, total):
    out = np.zeros(total); i = int(start * SR); n = min(len(sig), total - i)
    if n > 0: out[i:i + n] = sig[:n]
    return out
def lowpass(x, cutoff):                # one pole, cutoff may be an array
    y = np.zeros_like(x); a = 1 - np.exp(-2 * np.pi * np.asarray(cutoff) / SR); a = np.broadcast_to(a, x.shape); s = 0.0
    for i in range(len(x)):
        s += a[i] * (x[i] - s); y[i] = s
    return y
rng = np.random.default_rng(3)
N = int(8.0 * SR); T = np.arange(N) / SR; mix = np.zeros(N)
# distant low drone from the dark
mix += (np.sin(2 * np.pi * 55 * T) * 0.5 + np.sin(2 * np.pi * 82.4 * T) * 0.25) * np.clip(T / 1.2, 0, 1) * np.clip((3.9 - T) / 0.6, 0, 1) * 0.35
# rising synth while the energy gathers: a detuned saw stack sweeping up, filter opening with it
n2 = int(3.0 * SR); t2 = np.arange(n2) / SR; f = 110 * (2 ** (t2 / 3.0 * 2.0)); ph = 2 * np.pi * np.cumsum(f) / SR
saw = sum(((ph * d / (2 * np.pi)) % 1.0 * 2 - 1) for d in (1.0, 1.007, 0.993, 2.0)) / 4
rise = lowpass(saw, 300 + 3500 * (t2 / 3.0) ** 2) * (t2 / 3.0) ** 1.6
mix += at(rise * 0.45, 0.73, N)
# metallic assembly: the J and the K seating
def clank(base, dur=0.35):
    t = np.arange(int(dur * SR)) / SR
    return sum(np.sin(2 * np.pi * base * r * t) * np.exp(-t / (0.11 / (i + 1) ** 0.5)) / (i + 1) for i, r in enumerate((1.0, 2.76, 5.4, 8.93))) * 0.5 + rng.standard_normal(len(t)) * np.exp(-t / 0.008) * 0.5
mix += at(clank(540) * 0.4, 117 / FPS, N) + at(clank(660) * 0.4, 121 / FPS, N)
# the crown locks: deep bass hit with a pitch drop, plus a bright strike
t3 = np.arange(int(1.6 * SR)) / SR; fb = 38 + 90 * np.exp(-t3 / 0.07); hit = np.sin(2 * np.pi * np.cumsum(fb) / SR) * np.exp(-t3 / 0.55) + rng.standard_normal(len(t3)) * np.exp(-t3 / 0.03) * 0.5
mix += at(hit * 0.95, 128 / FPS, N) + at(clank(880, 0.6) * 0.35, 128 / FPS, N)
# holographic pulse: airy shimmer gliding up
t4 = np.arange(int(1.0 * SR)) / SR; sh = np.sin(2 * np.pi * np.cumsum(1800 + 2200 * t4) / SR) * 0.12 + lowpass(rng.standard_normal(len(t4)), 6000) * 0.1
mix += at(sh * np.sin(np.pi * t4 / 1.0) ** 2, 131 / FPS, N)
# warm chord under the name, and a soft whoosh for the light streak
t5 = np.arange(int(2.7 * SR)) / SR; chord = sum(np.sin(2 * np.pi * fq * t5) for fq in (110, 220, 277.18, 329.63, 440)) / 5
mix += at(chord * np.clip(t5 / 0.5, 0, 1) * np.clip((2.7 - t5) / 0.9, 0, 1) * 0.3, 3.8, N)
t6 = np.arange(int(1.0 * SR)) / SR; wh = lowpass(rng.standard_normal(len(t6)), 800 + 5000 * np.sin(np.pi * t6) ** 2) * np.sin(np.pi * t6) ** 2
mix += at(wh * 0.22, 186 / FPS, N)
# room: a short synthetic reverb, then stereo with a slight offset
ir = rng.standard_normal(int(1.1 * SR)) * np.exp(-np.arange(int(1.1 * SR)) / SR / 0.32); ir[0] = 0
wet = np.fft.irfft(np.fft.rfft(mix, N + len(ir)) * np.fft.rfft(ir, N + len(ir)))[:N]; wet /= max(1e-6, np.abs(wet).max())
out = mix + wet * 0.22 * np.abs(mix).max()
out *= np.clip((6.5 - T) / 0.35, 0, 1); out = np.tanh(out * 1.3); out /= np.abs(out).max() / 0.92
L = out; R = np.roll(out, 90) * 0.97
wav = os.path.join(D, "JaKingStudios_Logo.wav")
with wave.open(wav, "wb") as w:
    w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR); w.writeframes((np.stack([L, R], 1) * 32767).astype("<i2").tobytes())
status.append("audio written")

# ---------------------------------------------------------------- bloom and vignette
def box(a, r, axis):
    pad = [(0, 0)] * a.ndim; pad[axis] = (r + 1, r); c = np.cumsum(np.pad(a, pad, mode="edge"), axis=axis, dtype=np.float32)
    n = a.shape[axis]; hi = np.take(c, range(2 * r + 1, 2 * r + 1 + n), axis=axis); lo = np.take(c, range(0, n), axis=axis); return (hi - lo) / (2 * r + 1)
def blur(a, r):
    for _ in range(3): a = box(box(a, r, 0), r, 1)
    return a
done = 0; vig = None
for f in range(1, END + 1):
    src = os.path.join(FR, "f_%04d.png" % f); dst = os.path.join(BL, "b_%04d.png" % f)
    if not os.path.exists(src): continue
    if os.path.exists(dst): done += 1; continue
    im = bpy.data.images.load(src); im.colorspace_settings.name = 'Non-Color'; w, h = im.size
    px = np.empty(w * h * 4, dtype=np.float32); im.pixels.foreach_get(px); px = px.reshape(h, w, 4); rgb = px[:, :, :3]
    lum = rgb.max(axis=2, keepdims=True); bright = rgb * np.clip((lum - 0.7) / 0.3, 0, 1)
    small = bright[::4, ::4]; b1 = blur(small, 3); b2 = blur(small, 14)
    glow = np.repeat(np.repeat(b1 * 0.55 + b2 * 0.75, 4, axis=0), 4, axis=1)[:h, :w]
    res = 1 - (1 - rgb) * (1 - np.clip(glow, 0, 1))
    if vig is None:
        yy, xx = np.mgrid[0:h, 0:w]; d2 = ((xx - w / 2) / (w / 2)) ** 2 + ((yy - h / 2) / (h / 2)) ** 2; vig = (1 - 0.22 * np.clip(d2 - 0.35, 0, 1.6))[:, :, None].astype(np.float32)
    fade = min(1.0, (f - 1) / 6.0, (END - f) / 14.0); px[:, :, :3] = np.clip(res * vig, 0, 1) * max(0.0, fade); px[:, :, 3] = 1
    o = bpy.data.images.new("o", w, h, alpha=False); o.colorspace_settings.name = 'Non-Color'; o.pixels.foreach_set(px.ravel()); o.filepath_raw = dst; o.file_format = 'PNG'; o.save()
    bpy.data.images.remove(o); bpy.data.images.remove(im); done += 1
status.append("bloom frames %d" % done)
import shutil
last = os.path.join(BL, "b_%04d.png" % END)
if os.path.exists(last): shutil.copy2(last, os.path.join(D, "JaKingStudios_Logo_final.png"))

# ---------------------------------------------------------------- encode
try:
    bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene
    sc.render.fps = FPS; sc.frame_start = 1; sc.frame_end = END; sc.render.resolution_x = 1920; sc.render.resolution_y = 1080; sc.render.resolution_percentage = 100
    try: sc.view_settings.view_transform = 'Standard'
    except Exception: pass
    se = sc.sequence_editor_create(); strips = se.strips if hasattr(se, "strips") else se.sequences
    st = strips.new_image("frames", os.path.join(BL, "b_0001.png"), 1, 1)
    for f in range(2, END + 1): st.elements.append("b_%04d.png" % f)
    snd = strips.new_sound("audio", wav, 2, 1)
    try: sc.render.image_settings.media_type = 'VIDEO'
    except Exception: pass
    sc.render.image_settings.file_format = 'FFMPEG'; ff = sc.render.ffmpeg; ff.format = 'MPEG4'; ff.codec = 'H264'; ff.constant_rate_factor = 'HIGH'; ff.ffmpeg_preset = 'GOOD'; ff.audio_codec = 'AAC'; ff.audio_bitrate = 192; ff.gopsize = 15
    try: ff.audio_mixrate = SR
    except Exception: pass
    sc.render.filepath = os.path.join(D, "JaKingStudios_Logo.mp4"); sc.render.use_file_extension = False
    bpy.ops.render.render(animation=True)
    mp4 = sc.render.filepath; status.append("mp4 %s %d bytes" % ("ok" if os.path.exists(mp4) else "MISSING", os.path.getsize(mp4) if os.path.exists(mp4) else 0))
except Exception as e:
    status.append("encode failed: " + repr(e)[:300])
open(os.path.join(D, "post_status_v2.txt"), "w").write("\n".join(status) + "\n")
print("POST", status)
