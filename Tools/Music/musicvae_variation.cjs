// Local symbolic variation only: no audio upload or paid generation.
const fs = require('node:fs');
const path = require('node:path');
const { createRequire } = require('node:module');

async function main() {
  const root = path.resolve(__dirname, '../..');
  const packageRoot = process.argv[2];
  if (!packageRoot) throw new Error('Pass the isolated Magenta installation directory.');
  const localRequire = createRequire(path.resolve(packageRoot, 'package.json'));
  const tf = localRequire('@tensorflow/tfjs');
  const { MusicVAE } = localRequire('@magenta/music/node/music_vae');
  const checkpoint = 'https://storage.googleapis.com/magentadata/js/checkpoints/music_vae/mel_2bar_small';
  const phrase = [[0, 74, 3], [4, 76, 2], [6, 81, 3], [12, 78, 3],
    [16, 76, 2], [20, 74, 3], [26, 71, 2], [28, 69, 3]];
  const seed = {
    quantizationInfo: { stepsPerQuarter: 4 }, totalQuantizedSteps: 32,
    tempos: [{ time: 0, qpm: 100 }],
    timeSignatures: [{ time: 0, numerator: 4, denominator: 4 }],
    notes: phrase.map(([start, pitch, length]) => ({ pitch,
      quantizedStartStep: start, quantizedEndStep: start + length, velocity: 80 }))
  };
  await tf.ready();
  const model = new MusicVAE(checkpoint);
  try {
    console.log('Loading public MusicVAE checkpoint; inference backend:', tf.getBackend());
    await model.initialize();
    const started = Date.now();
    const variations = await model.similar(seed, 1, 0.8, 0.6);
    if (!variations[0]?.notes?.length) throw new Error('Model produced an empty phrase.');
    const output = path.join(root, 'Music/ai-refinement');
    fs.mkdirSync(output, { recursive: true });
    fs.writeFileSync(path.join(output, 'musicvae-raw.json'), JSON.stringify({
      model: 'Magenta MusicVAE mel_2bar_small', checkpoint,
      package: '@magenta/music@1.23.1', backend: tf.getBackend(),
      parameters: { samples: 1, similarity: 0.8, temperature: 0.6 },
      inferenceMilliseconds: Date.now() - started,
      note: 'Stochastic inference; frozen raw output retained. Output tempo metadata defaults to 120; game rendering uses 100 BPM.',
      seed, variations
    }, null, 2) + '\n');
    console.log(JSON.stringify(variations[0].notes.map(n =>
      [n.quantizedStartStep, n.pitch, n.quantizedEndStep])));
  } finally {
    model.dispose();
  }
}
main().catch(error => { console.error(error.message); process.exitCode = 1; });
