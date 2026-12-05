/**
 * Web Audio API tone generator for speaker tests.
 * Generates sine wave tones with stereo panning and dynamic compression.
 */

export type ToneChannel = "left" | "right" | "both";

export interface ToneConfig {
  frequency: number;
  channel: ToneChannel;
  duration?: number;  // ms, undefined = continuous
  volume?: number;    // 0-1
}

export interface PlayingTone {
  stop: () => void;
  setVolume: (vol: number) => void;
}

export function playTone(ctx: AudioContext, config: ToneConfig): PlayingTone {
  const { frequency, channel, volume = 0.5 } = config;

  const oscillator = ctx.createOscillator();
  const gainNode = ctx.createGain();
  const pannerNode = ctx.createStereoPanner();
  const compressor = ctx.createDynamicsCompressor();

  oscillator.type = "sine";
  oscillator.frequency.value = frequency;
  gainNode.gain.setValueAtTime(volume, ctx.currentTime);

  switch (channel) {
    case "left":  pannerNode.pan.value = -1; break;
    case "right": pannerNode.pan.value = 1;  break;
    case "both":  pannerNode.pan.value = 0;  break;
  }

  // Dynamics compressor setup to protect hardware speakers from peak clipping
  compressor.threshold.setValueAtTime(-24, ctx.currentTime);
  compressor.knee.setValueAtTime(30, ctx.currentTime);
  compressor.ratio.setValueAtTime(12, ctx.currentTime);
  compressor.attack.setValueAtTime(0.003, ctx.currentTime);
  compressor.release.setValueAtTime(0.25, ctx.currentTime);

  oscillator.connect(gainNode);
  gainNode.connect(pannerNode);
  pannerNode.connect(compressor);
  compressor.connect(ctx.destination);
  oscillator.start();

  let timeoutId: ReturnType<typeof setTimeout> | null = null;
  if (config.duration) {
    timeoutId = setTimeout(() => {
      try { oscillator.stop(); } catch {}
    }, config.duration);
  }

  return {
    stop: () => {
      if (timeoutId) clearTimeout(timeoutId);
      try { oscillator.stop(); } catch {}
      try { oscillator.disconnect(); gainNode.disconnect(); pannerNode.disconnect(); compressor.disconnect(); } catch {}
    },
    setVolume: (vol: number) => {
      // Smooth linear transition to prevent pop click noises
      gainNode.gain.linearRampToValueAtTime(vol, ctx.currentTime + 0.05);
    }
  };
}

export const FREQUENCY_TESTS = [
  { freq: 60,    label: "60 Hz",    descVi: "Bass sâu",    descEn: "Deep bass" },
  { freq: 250,   label: "250 Hz",   descVi: "Bass",        descEn: "Bass" },
  { freq: 1000,  label: "1 kHz",    descVi: "Mid",         descEn: "Mid" },
  { freq: 4000,  label: "4 kHz",    descVi: "Treble",      descEn: "Treble" },
  { freq: 8000,  label: "8 kHz",    descVi: "Treble cao",  descEn: "High treble" },
  { freq: 16000, label: "16 kHz",   descVi: "Âm cao",      descEn: "Ultra high" },
];
