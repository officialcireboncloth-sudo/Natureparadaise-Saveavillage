// The sounds of hunting, layered from modelled parts: a plucked string, struck wood, moving air, soft bodies.
// node buat.mjs <output folder>   ->  one 44.1 kHz mono WAV per take ("Bow 1.wav", "Bow 2.wav", ...)
import fs from 'node:fs'; import path from 'node:path';
const R = 44100, out = process.argv[2], TAU = 2 * Math.PI;
let seed = 1;
const rnd = () => { seed = (seed * 1664525 + 1013904223) >>> 0; return seed / 4294967296; };
const noise = () => rnd() * 2 - 1, vary = a => 1 + (rnd() * 2 - 1) * a, clamp = (x, a = 0, b = 1) => Math.min(b, Math.max(a, x));
const mix = (a, b, t) => a + (b - a) * t, glide = (a, b, t) => a * Math.pow(b / a, clamp(t));
class Take {
  constructor(sec) { this.d = new Float64Array(Math.ceil(sec * R)); this.sec = sec; }
  add(at, sec, f) { const s = Math.round(at * R), n = Math.round(sec * R); for (let i = 0; i < n && s + i < this.d.length; i++) this.d[s + i] += f(i / R, i); return this; }
  // Struck body: [Hz, seconds to die, loudness]...
  modes(at, list, gain = 1) { for (const [hz, die, g] of list) { const w = TAU * hz * vary(.025), p = rnd() * .6; this.add(at, die * 7, t => Math.sin(w * t + p) * Math.exp(-t / die) * g * gain * clamp(t / .0004)); } return this; }
  // A falling thump.
  thump(at, from, to, die, gain) { let ph = 0; return this.add(at, die * 6, t => { ph += glide(from, to, t / (die * 1.6)) / R; return Math.sin(TAU * ph) * Math.exp(-t / die) * gain * clamp(t / .0012); }); }
  // Filtered noise; hz(t), env(t); kind 'band' | 'low' | 'high'.
  air(at, sec, hz, q, env, gain, kind = 'band') {
    let lo = 0, ba = 0, lo2 = 0, ba2 = 0;
    return this.add(at, sec, t => {
      const f = 2 * Math.sin(Math.PI * Math.min(hz(t), 10000) / (R * 2)), k = 1 / q; let v = 0;
      const x = noise();
      for (let o = 0; o < 2; o++) { const hi = x - lo - k * ba; ba += f * hi; lo += f * ba; v = kind === 'low' ? lo : kind === 'high' ? hi : ba * k; }
      if (kind === 'band') { for (let o = 0; o < 2; o++) { const hi = v - lo2 - k * ba2; ba2 += f * hi; lo2 += f * ba2; } v = ba2 * k * 1.6; }
      return v * env(t) * gain;
    });
  }
  // A real plucked string (Karplus-Strong): bright at first, the overtones die sooner.
  string(at, hz, die, dull, gain) {
    const n = Math.max(2, Math.round(R / hz)), line = new Float64Array(n); let s = 0;
    for (let i = 0; i < n; i++) { s += (noise() - s) * (1 - dull * .6); line[i] = s * Math.min(1, 8 * Math.min(i, n - i) / n); }
    const loss = Math.pow(.001, 1 / (die * hz)); let k = 0, last = 0;
    return this.add(at, die * 1.4, () => { const v = line[k]; const next = line[(k + 1) % n]; line[k] = loss * mix(v, next, .5 * dull + .02); k = (k + 1) % n; last = v; return v * gain; });
  }
  save(name, { room = .16, peak = .89, drive = 1.2 } = {}) {
    const tail = Math.round(.09 * R), n = this.d.length + tail, d = new Float64Array(n); d.set(this.d);
    // Open air: a few soft early echoes from trees and ground.
    let lp = 0; for (const [ms, g] of [[11, .7], [23, .5], [37, .38], [58, .22]]) { const o = Math.round(ms * R / 1000); lp = 0; for (let i = 0; i < this.d.length && i + o < n; i++) { lp += (this.d[i] - lp) * .22; d[i + o] += lp * g * room; } }
    let hp = 0, prev = 0, top = 0;
    for (let i = 0; i < n; i++) { hp = .9955 * (hp + d[i] - prev); prev = d[i]; d[i] = hp; top = Math.max(top, Math.abs(hp)); }
    let after = 0; for (let i = 0; i < n; i++) { d[i] = Math.tanh(d[i] / top * drive); after = Math.max(after, Math.abs(d[i])); }
    let end = n; while (end > R * .1 && Math.abs(d[end - 1]) < after * .0015) end--;
    const b = Buffer.alloc(44 + end * 2); b.write('RIFF', 0); b.writeUInt32LE(36 + end * 2, 4); b.write('WAVEfmt ', 8); b.writeUInt32LE(16, 16); b.writeUInt16LE(1, 20); b.writeUInt16LE(1, 22); b.writeUInt32LE(R, 24); b.writeUInt32LE(R * 2, 28); b.writeUInt16LE(2, 32); b.writeUInt16LE(16, 34); b.write('data', 36); b.writeUInt32LE(end * 2, 40);
    for (let i = 0; i < end; i++) b.writeInt16LE(Math.round(d[i] / after * peak * clamp((end - i) / 400) * 32767), 44 + i * 2);
    fs.writeFileSync(path.join(out, name + '.wav'), b);
    // Report: length, loudness, and where the energy lies (centroid) at the start and later.
    const cent = (a, z) => { let num = 0, den = 0; for (let h = 60; h < 9000; h *= 1.12) { let re = 0, im = 0; for (let i = a; i < z; i += 2) { re += d[i] * Math.cos(TAU * h * i / R); im += d[i] * Math.sin(TAU * h * i / R); } const e = (re * re + im * im) * h; num += e * Math.log(h); den += e; } return Math.round(Math.exp(num / den)); };
    let rms = 0; for (let i = 0; i < end; i++) rms += d[i] * d[i]; const a = Math.min(end, Math.round(.05 * R));
    console.log(name.padEnd(14), (end / R).toFixed(2) + 's', 'rms ' + Math.sqrt(rms / end).toFixed(2), 'awal ' + cent(0, a) + ' Hz', 'lalu ' + cent(a, Math.min(end, a + Math.round(.15 * R))) + ' Hz');
  }
}
const bell = (peak, width) => t => Math.exp(-Math.pow((t - peak) / width, 2)), fall = (rise, die) => t => clamp(t / rise) * Math.exp(-Math.max(0, t - rise) / die);
const takes = (name, count, make, options) => { for (let i = 1; i <= count; i++) { seed = [...name].reduce((s, c) => s * 31 + c.charCodeAt(0) >>> 0, 7) + i * 7919; make(i).save(count > 1 ? `${name} ${i}` : name, options); } };

// The string slaps home, the limbs kick, the arrow leaves with a hiss that falls as it goes.
takes('Bow', 3, () => { const p = vary(.05); return new Take(.62)
  .air(0, .03, () => 4200, .8, t => Math.exp(-t / .0035), 1.1, 'high').string(.001, 132 * p, .26, .75, 1.5).string(.003, 266 * p, .12, .6, .5)
  .thump(0, 118 * p, 62, .045, .95).modes(.001, [[318, .026, .34], [585, .018, .26], [968, .012, .2], [1720, .006, .14]])
  .air(.012, .5, t => glide(3900, 950, t / .34), 1.3, t => fall(.022, .105)(t) * (1 + .3 * Math.sin(TAU * 64 * t)), 1.15); });
// Rubber snaps and slaps on the fork, the stone whirrs off.
takes('Sling', 3, () => { const p = vary(.06); let ph = 0; return new Take(.46)
  .add(0, .12, t => { ph += glide(620 * p, 150, t / .045) / R; return (Math.sin(TAU * ph) + .4 * Math.sin(TAU * 2.02 * ph)) * Math.exp(-t / .022) * .8; })
  .air(0, .03, () => 2300, .9, t => Math.exp(-t / .005), 1.2).air(.016, .03, () => 1500, 1, t => Math.exp(-t / .006), .7)
  .modes(.002, [[705, .016, .42], [1180, .011, .3], [2150, .006, .16]]).thump(.001, 190, 95, .02, .5)
  .air(.02, .38, t => glide(3000 * p, 1350, t / .3), 7, t => fall(.03, .1)(t) * (.6 + .4 * Math.sin(TAU * (46 - 40 * t) * t)), 1.5); });
// A heavy shaft swung past the ear: low air first, a brighter edge as it leaves, the wood humming.
takes('Throw', 3, () => { const p = vary(.06), hum = 58 * p; return new Take(.66)
  .air(0, .6, t => 240 + 820 * bell(.15, .085)(t), 1.1, bell(.15, .085), 1.9).air(.03, .4, t => 1700 + 1500 * bell(.12, .06)(t), 1.2, bell(.125, .05), .75)
  .air(0, .12, () => 3600, .7, t => bell(.03, .02)(t) * (.5 + .5 * rnd()), .22)
  .add(.14, .46, t => Math.sin(TAU * hum * 2 * t) * (.55 + .45 * Math.sin(TAU * 17 * t)) * Math.exp(-t / .13) * .28); });
takes('Stab', 3, () => { const p = vary(.07); return new Take(.34)
  .air(0, .3, t => (420 + 1500 * bell(.07, .035)(t)) * p, 1.2, bell(.07, .036), 1.9).air(.02, .2, () => 3600, 1, bell(.06, .02), .5).thump(.05, 120, 70, .03, .3); });
// Wood under strain: many tiny slips, closer and closer, and the string rubbing the fingers.
takes('Draw', 2, () => { const s = new Take(.86); for (let t = .03; t < .8;) { const k = t / .8, g = (.25 + .75 * k) * (.35 + .65 * rnd()); s.modes(t, [[430 + 90 * k, .009, .5], [870 + 150 * k, .006, .42], [1460, .004, .3], [2350, .0025, .2]], g); t += mix(.04, .017, k) * vary(.45); }
  return s.air(0, .84, t => 800 + 900 * t, 2.2, t => clamp(t / .1) * clamp((.84 - t) / .1) * (.5 + .5 * Math.sin(TAU * 9 * t) ** 2), .16); }, { peak: .7 });
takes('DrawSling', 2, () => { const s = new Take(.5); for (let t = .02; t < .44;) { const k = t / .44; s.modes(t, [[620 + 620 * k, .006, .5], [1240 + 1100 * k, .004, .3]], (.3 + .7 * k) * (.4 + .6 * rnd())); t += mix(.013, .0075, k) * vary(.3); }
  return s.air(0, .48, t => glide(520, 1500, t / .46), 5, t => clamp(t / .08) * clamp((.48 - t) / .06), .4); }, { peak: .7 });
// Full power: a small clear glint.
takes('Ready', 1, () => new Take(.5).modes(0, [[1318.5, .11, .5], [1975.5, .09, .34], [2637, .06, .22], [5274, .02, .1]]).air(0, .05, () => 6000, .8, t => Math.exp(-t / .008), .12), { peak: .6 });
// Into an animal: a tick of the point, a deep soft body, the shaft shivering after it.
takes('Hit', 3, () => { const p = vary(.06); return new Take(.46).air(0, .02, () => 3400, .8, t => Math.exp(-t / .003), .8).thump(0, 210 * p, 88, .034, 1.1)
  .air(0, .12, t => glide(1900, 420, t / .06), .8, t => Math.exp(-t / .024), 1.3, 'low').modes(.001, [[262, .022, .5], [510, .016, .6], [1180, .009, .5]])
  .add(.012, .4, t => Math.sin(TAU * 152 * p * t) * Math.sin(TAU * 27 * t) ** 2 * Math.exp(-t / .1) * .3); });
takes('HitStone', 3, () => { const p = vary(.07); return new Take(.3).modes(0, [[540 * p, .013, .6], [1130 * p, .008, .4], [2480, .004, .22]]).thump(0, 260 * p, 120, .02, .9).air(0, .06, () => 1300, .8, t => Math.exp(-t / .012), .9, 'low'); });
takes('HitSpear', 3, () => { const p = vary(.05); return new Take(.58).air(0, .03, () => 2800, .8, t => Math.exp(-t / .005), .9).thump(0, 165 * p, 46, .075, 1.5)
  .air(0, .2, t => glide(1500, 260, t / .1), .8, t => Math.exp(-t / .04), 1.7, 'low').modes(.002, [[196, .04, .5], [388, .028, .6], [735, .018, .6], [1390, .009, .45]]).air(.03, .12, () => 700, 1.4, t => Math.exp(-t / .03), .6); }, { drive: 1.6 });
// A hit on the head: a ringing edge over the blow.
takes('Crit', 1, () => new Take(.8).modes(0, [[1174.7, .16, .4], [1760, .2, .5], [2637, .14, .36], [3520, .09, .28], [4699, .05, .2]]).thump(0, 230, 60, .06, .8).air(0, .22, t => glide(7000, 2500, t / .15), 1, t => Math.exp(-t / .045), .5).modes(.055, [[2349.3, .15, .26], [3520, .1, .16]]), { peak: .8, room: .25 });
// It goes down: two falls of a heavy body into grass.
takes('Down', 2, () => { const s = new Take(.8); for (const [at, g] of [[0, 1], [.15, .6]]) s.thump(at, 120 * vary(.06), 42, .085, 1.3 * g).air(at, .25, t => glide(900, 180, t / .12), .8, t => Math.exp(-t / .055), 1.3 * g, 'low').air(at + .01, .3, () => 3300, .8, t => fall(.02, .07)(t) * (.4 + .6 * rnd()), .35 * g); return s; }, { drive: 1.5 });
// Into wood, with the shaft quivering; and into soil.
takes('StickWood', 3, () => { const p = vary(.08); return new Take(.6).air(0, .02, () => 3000, .8, t => Math.exp(-t / .003), .8).modes(0, [[295 * p, .03, .7], [640 * p, .02, .5], [1210 * p, .012, .34], [2260, .005, .2]]).thump(0, 170, 85, .025, .8)
  .add(.008, .55, t => (Math.sin(TAU * 168 * p * t) + .4 * Math.sin(TAU * 337 * p * t)) * (.5 + .5 * Math.cos(TAU * 31 * t)) * Math.exp(-t / .13) * .5); });
takes('Thud', 3, () => new Take(.36).thump(0, 150 * vary(.08), 64, .035, 1).air(0, .14, t => glide(2600, 600, t / .07), .8, t => Math.exp(-t / .026), 2.2, 'low').air(.004, .2, () => 3600, .8, t => fall(.006, .035)(t) * (.4 + .6 * rnd()), .4));
takes('StoneClack', 3, () => { const p = vary(.1); return new Take(.32).modes(0, [[1420 * p, .012, .6], [2730 * p, .008, .45], [4100 * p, .005, .3], [690 * p, .012, .4]]).air(0, .02, () => 5000, .8, t => Math.exp(-t / .003), .7).modes(.085 * vary(.2), [[1560 * p, .008, .22], [2900 * p, .005, .16]]); });
