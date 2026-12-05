"""Makes the game's music and sound effects as WAV files.

Every sound is made from simple sound waves and noise, so it is ours and free to use.
Needs only Python 3. Run it from the main project folder:

    python3 Game/ParcelRush/ArtSource/make_game_sounds.py

It saves the files in Game/ParcelRush/Assets/Resources/Audio/ (ParcelPanicAudio.cs plays them):
    music_loop.wav        background music, 32 seconds, repeats (120 beats a minute)
    pickup_pop.wav        you pick up a parcel
    delivery_ding.wav     you deliver a parcel
    car_horn.wav          a car hits you
    tick.wav / tock.wav   the last 10 seconds of the timer
    times_up.wav          whistle when time runs out
"""
import functools
import math
import os
import random
import struct
import wave

RATE = 44100
OUT_DIR = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets", "Resources", "Audio")
TAU = 2.0 * math.pi


# ---------------------------------------------------------------- small tools

def silence(seconds):
    return [0.0] * int(seconds * RATE)


def midi_hz(note):
    return 440.0 * 2.0 ** ((note - 69) / 12.0)


def lowpass(samples, cutoff):
    """Makes a sound softer (takes away the high sounds)."""
    a = 1.0 - math.exp(-TAU * cutoff / RATE)
    out, y = [], 0.0
    for x in samples:
        y += a * (x - y)
        out.append(y)
    return out


def highpass(samples, cutoff):
    low = lowpass(samples, cutoff)
    return [x - l for x, l in zip(samples, low)]


def add(buffer, sound, start, gain=1.0, wrap=False):
    """Adds a sound into the mix at sample number start. wrap=True: the end goes round to the start (for the music loop)."""
    n = len(buffer)
    for i, s in enumerate(sound):
        j = start + i
        if j >= n:
            if not wrap:
                break
            j %= n
        buffer[j] += s * gain


def fade(samples, fade_in=0.002, fade_out=0.004):
    n = len(samples)
    a, b = int(fade_in * RATE), int(fade_out * RATE)
    for i in range(min(a, n)):
        samples[i] *= i / a
    for i in range(min(b, n)):
        samples[n - 1 - i] *= i / b
    return samples


def normalize(samples, peak=0.89):
    top = max(abs(s) for s in samples) or 1.0
    return [s * peak / top for s in samples]


def save(name, samples, peak=0.89):
    samples = normalize(samples, peak)
    path = os.path.join(OUT_DIR, name)
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(b"".join(struct.pack("<h", int(max(-1.0, min(1.0, s)) * 32767)) for s in samples))
    print("wrote %-20s %5.2f s" % (name, len(samples) / RATE))


@functools.lru_cache(maxsize=None)   # the music uses the same notes many times: make each one only once
def tone(freq, seconds, harmonics=((1, 1.0),), decay=None, attack=0.003, vibrato=0.0, vib_rate=5.5, sweep_to=None):
    """Makes one note from sine waves. decay = how fast it fades, in seconds (None = no fade).
    sweep_to = slide the pitch to this frequency during the note."""
    n = int(seconds * RATE)
    out, phase = [], 0.0
    for i in range(n):
        t = i / RATE
        f = freq if sweep_to is None else freq + (sweep_to - freq) * (i / n)
        if vibrato:
            f *= 1.0 + vibrato * math.sin(TAU * vib_rate * t)
        phase += TAU * f / RATE
        s = 0.0
        for k, amp in harmonics:
            s += amp * math.sin(k * phase)
        env = min(1.0, t / attack) if attack > 0 else 1.0
        if decay:
            env *= math.exp(-t / decay)
        out.append(s * env)
    return fade(out)


SQUARE = tuple((k, 1.0 / k) for k in (1, 3, 5, 7, 9, 11))          # soft square wave (old video game sound)
SAW = tuple((k, 1.0 / k) for k in range(1, 16))                     # saw wave (buzzy, for the bass)
TRIANGLE = tuple((k, (1.0 if (k // 2) % 2 == 0 else -1.0) / (k * k)) for k in (1, 3, 5, 7))


# ---------------------------------------------------------------- drums for the music

def kick():
    n = int(0.28 * RATE)
    out, phase = [], 0.0
    for i in range(n):
        t = i / RATE
        f = 45.0 + 110.0 * math.exp(-t / 0.035)
        phase += TAU * f / RATE
        out.append(math.sin(phase) * math.exp(-t / 0.11))
    return fade(out, 0.0005)


def snare(rng):
    n = int(0.22 * RATE)
    noise = highpass([rng.uniform(-1, 1) for _ in range(n)], 1200)
    out = []
    for i in range(n):
        t = i / RATE
        body = math.sin(TAU * 185 * t) * math.exp(-t / 0.035)
        out.append(0.75 * noise[i] * math.exp(-t / 0.055) + 0.5 * body)
    return fade(out, 0.0005)


def hat(rng, length):
    n = int(length * 6 * RATE)
    noise = highpass(highpass([rng.uniform(-1, 1) for _ in range(n)], 6000), 6000)
    return fade([noise[i] * math.exp(-(i / RATE) / length) for i in range(n)], 0.0005)


# ---------------------------------------------------------------- music

def make_music():
    rng = random.Random(7)
    bpm = 120.0
    beat = 60.0 / bpm
    bars = 16
    total = int(bars * 4 * beat * RATE)
    mix = [0.0] * total

    def at(bar, beat_in_bar):
        return int(((bar * 4) + beat_in_bar) * beat * RATE)

    # chords, one per bar: C, Am, F, G (three notes each, as MIDI note numbers)
    chords = [(60, 64, 67), (57, 60, 64), (53, 57, 60), (55, 59, 62)]

    k, sn = kick(), snare(rng)
    closed, open_hat = hat(rng, 0.018), hat(rng, 0.07)
    for bar in range(bars):
        # drums: kick on beats 1 and 3 (and an extra one every other bar), snare on 2 and 4, hi-hat every half beat
        for b in (0, 2):
            add(mix, k, at(bar, b), 0.95, wrap=True)
        if bar % 2 == 1:
            add(mix, k, at(bar, 1.5), 0.6, wrap=True)
        for b in (1, 3):
            add(mix, sn, at(bar, b), 0.55, wrap=True)
        for e in range(8):
            h = open_hat if e % 2 == 1 and e in (3, 7) else closed
            add(mix, h, at(bar, e * 0.5), 0.16 if e % 2 else 0.10, wrap=True)
        if bar % 4 == 3:  # small drum fill every 4 bars
            for b in (3.25, 3.5, 3.75):
                add(mix, sn, at(bar, b), 0.32, wrap=True)

        root, third, fifth = chords[bar % 4]

        # bass: bouncy notes every half beat, jumping up an octave twice a bar
        for e in range(8):
            note = root - 24 + (12 if e in (3, 7) else 0)
            if e == 6:
                note = fifth - 24
            n = tone(midi_hz(note), beat * 0.48, SAW, decay=0.16, attack=0.004)
            add(mix, lowpass(n, 900), at(bar, e * 0.5), 0.34, wrap=True)

        # short chords between the beats (makes it bouncy)
        for b in (0.5, 1.5, 2.5, 3.5):
            for note in (root, third, fifth):
                add(mix, tone(midi_hz(note), 0.22, TRIANGLE, decay=0.07), at(bar, b), 0.07, wrap=True)

        # broken chords (one note every half beat) from bar 5
        if bar >= 4:
            pattern = (root + 12, third + 12, fifth + 12, third + 12, root + 24, fifth + 12, third + 12, fifth + 12)
            for s in range(8):
                n = tone(midi_hz(pattern[s]), beat * 0.45, ((1, 1.0), (2, 0.25)), decay=0.09)
                add(mix, n, at(bar, s * 0.5), 0.07, wrap=True)

    # the tune, bars 9-16. Each note: (beat, length in beats, MIDI note). One list per bar
    melody = [
        [(0, 1, 76), (1, .5, 79), (1.5, .5, 76), (2, 1, 72), (3, .5, 74), (3.5, .5, 76)],
        [(0, 1, 72), (1, 1, 69), (2, 1.5, 76), (3.5, .5, 74)],
        [(0, .5, 72), (.5, .5, 74), (1, 1, 77), (2, 1, 81), (3, 1, 79)],
        [(0, 1.5, 79), (1.5, .5, 77), (2, 1, 74), (3, 1, 71)],
        [(0, .5, 76), (.5, .5, 76), (1, 1, 79), (2, 1, 84), (3, 1, 79)],
        [(0, 1, 81), (1, .5, 79), (1.5, .5, 76), (2, 1, 72), (3, 1, 76)],
        [(0, .5, 77), (.5, .5, 81), (1, 1, 84), (2, .5, 81), (2.5, .5, 77), (3, 1, 81)],
        [(0, 1, 79), (1, 1, 83), (2, 1.5, 86)],
    ]
    for i, bar_notes in enumerate(melody):
        for b, length, note in bar_notes:
            n = tone(midi_hz(note), length * beat * 0.92, SQUARE, decay=0.45, attack=0.01, vibrato=0.004)
            add(mix, lowpass(n, 3500), at(8 + i, b), 0.2, wrap=True)

    save("music_loop.wav", mix, peak=0.8)


# ---------------------------------------------------------------- sound effects

def make_pickup_pop():
    pop = tone(260, 0.10, ((1, 1.0), (2, 0.3)), decay=0.035, attack=0.001, sweep_to=950)
    sparkle = tone(1320, 0.22, ((1, 1.0), (2, 0.2)), decay=0.06, attack=0.002)
    sparkle2 = tone(1760, 0.25, ((1, 1.0),), decay=0.07, attack=0.002)
    out = silence(0.36)
    add(out, pop, 0, 1.0)
    add(out, sparkle, int(0.05 * RATE), 0.35)
    add(out, sparkle2, int(0.10 * RATE), 0.3)
    save("pickup_pop.wav", fade(out), peak=0.85)


def bell(freq, seconds):
    partials = ((1, 1.0), (2.0, 0.45), (3.0, 0.22), (4.16, 0.12), (5.43, 0.06))
    n = int(seconds * RATE)
    out = []
    for i in range(n):
        t = i / RATE
        s = 0.0
        for ratio, amp in partials:
            s += amp * math.sin(TAU * freq * ratio * t) * math.exp(-t * (1.6 + ratio * 0.9))
        out.append(s * min(1.0, t / 0.002))
    return fade(out)


def make_delivery_ding():
    out = silence(1.5)
    add(out, bell(midi_hz(79), 1.3), 0, 0.8)                      # G5
    add(out, bell(midi_hz(84), 1.3), int(0.13 * RATE), 1.0)       # C6
    save("delivery_ding.wav", fade(out, 0.001, 0.05), peak=0.85)


def make_car_horn():
    def honk(seconds):
        n = int(seconds * RATE)
        out = []
        pa = pb = 0.0
        for i in range(n):
            t = i / RATE
            pa += TAU * 410.0 / RATE
            pb += TAU * 516.0 / RATE
            s = 0.0
            for k in range(1, 12):
                s += (math.sin(k * pa) + 0.9 * math.sin(k * pb)) / k
            env = min(1.0, t / 0.012) * min(1.0, (seconds - t) / 0.03)
            out.append(math.tanh(1.6 * s) * env)
        return lowpass(lowpass(out, 2600), 3200)
    out = silence(0.78)
    add(out, honk(0.17), 0)
    add(out, honk(0.42), int(0.24 * RATE))
    save("car_horn.wav", fade(out), peak=0.8)


def make_ticks():
    for name, freq in (("tick.wav", 2100), ("tock.wav", 1500)):
        rng = random.Random(freq)
        n = int(0.07 * RATE)
        click = highpass([rng.uniform(-1, 1) for _ in range(n)], 2500)
        out = []
        for i in range(n):
            t = i / RATE
            out.append(math.sin(TAU * freq * t) * math.exp(-t / 0.012) + 0.4 * click[i] * math.exp(-t / 0.004))
        save(name, fade(out, 0.0005, 0.01), peak=0.8)


def make_times_up():
    rng = random.Random(3)
    n = int(0.95 * RATE)
    breath = lowpass(highpass([rng.uniform(-1, 1) for _ in range(n)], 1800), 6000)
    out, phase = [], 0.0
    for i in range(n):
        t = i / RATE
        # referee whistle: two blows, with a fast wobble
        f = 2350.0 * (1.0 + 0.03 * math.sin(TAU * 28.0 * t))
        phase += TAU * f / RATE
        env = 0.0
        for start, end in ((0.0, 0.22), (0.32, 0.9)):
            if start <= t < end:
                env = min(1.0, (t - start) / 0.02, (end - t) / 0.03)
        out.append((math.sin(phase) + 0.25 * breath[i]) * env)
    save("times_up.wav", fade(lowpass(out, 7000), 0.002, 0.04), peak=0.7)


if __name__ == "__main__":
    os.makedirs(OUT_DIR, exist_ok=True)
    make_pickup_pop()
    make_delivery_ding()
    make_car_horn()
    make_ticks()
    make_times_up()
    make_music()
