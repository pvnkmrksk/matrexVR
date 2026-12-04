import fs from 'node:fs';
import path from 'node:path';
import {txt, lines, rect, circle, shape, line, im, heading, base, chapter, C, serif} from './story_layout.mjs';

const read = file => JSON.parse(fs.readFileSync(file, 'utf8'));
const pair = (count, denominator) => +denominator ? `${count}/${denominator}` : '—';
const signed = (number, precision = 1) =>
  (number < 0 ? '−' : number > 0 ? '+' : '') + Math.abs(number).toFixed(precision);

function table(scene, y, rows, widths, height = 37, size = 17) {
  scene.items.push({
    k: 'table', x: 64, y, w: widths.reduce((a, b) => a + b, 0), h: rows.length * height,
    rows, widths, rowHeight: height, fontSize: size, headerSize: size,
  });
}

function shortLabel(label) {
  return label
    .replace('Generated Moth, world size, ', '')
    .replace('Generated Bogong, angular size, ', 'Fixed dots · ')
    .replace('Recorded Moth, world size, 30 Hz · trajectory replay', 'Field-track replay · 30 Hz')
    .replace('TwoTreesBogong · DecisionConfig', 'Two-tree decision task')
    .replace('TwoTreesBogong · choice_skybox', 'Landmark / panorama')
    .replace(', 2° fixed angular size', ' · 2°')
    .replaceAll(', ', ' · ');
}

function dateSpan(first, last) {
  const start = first?.slice(5).replace('-', '/');
  const end = last?.slice(5).replace('-', '/');
  return start ? start === end ? start : `${start}–${end}` : '—';
}

export function appendix(visual) {
  const cinema = path.join(visual, 'cinema');
  const report = path.join(path.dirname(visual), 'results');
  const research = path.join(report, 'research-report');
  const work = path.join(cinema, 'work');
  const inputs = read(path.join(work, 'figure-values.json'));
  const packets = read(path.join(work, 'appendix-packets.json'));
  const study = read(path.join(cinema, 'study.json'));
  const lighting = read(path.join(cinema, 'lighting-evidence.json'));
  const novelty = study.population.filter_decomposition;
  const byID = new Map(inputs.config.map(row => [row.configuration_id, row]));
  const chronology = new Map(study.chronology.all_effective_configs.map(row => [row.configuration_id, row]));
  const source = name => path.join(visual, 'figures', name);
  const led = key => path.join(visual, 'stills', key + '-led.png');
  const pilot = (key, mode) => path.join(visual, 'work', 'lighting-pilot', key + '-' + mode, 'frame-00000.png');
  const scenes = [];
  function add(id, title, notes, bg = C.bg) {
    const scene = chapter('appendix-' + id, {title}, notes, bg);
    scenes.push(scene);
    return scene;
  }

  let slide = add('original', 'Original four-panel figure',
    'User-supplied four-panel screenshot, preserved as figures/original-polar-figure.jpg. The four counts are the sample sizes printed within the supplied plots. Apparatus-relative bearings are centered on each moth’s Milky Way reference. The exact screenshot selection was not present in the recovered analysis outputs.', C.paper);
  txt(slide, slide.title, 64, 43, 1152, 46, {font: serif, color: C.ink});
  im(slide, source('original-polar-figure.jpg'), 64, 117, 800.9, 548,
    'Supplied four-panel polar plot of leftward and rightward swarms, with and without flapping');
  txt(slide, 'Reported moths', 895, 190, 310, 29, {font: serif, color: C.ink});
  for (const [index, group] of inputs.groups.entries()) {
    const y = 252 + 72 * index;
    txt(slide, group.side + ' · ' + group.wing.toLowerCase(), 897, y + 8, 226, 20, {color: C.ink});
    txt(slide, group.reportedN, 1112, y, 92, 33,
      {font: serif, color: group.wing === 'Static' ? C.darkSky : C.darkGold, align: 'right'});
    line(slide, 898, y + 50, 1207, y + 50, '#d7cfc2');
  }
  lines(slide, ['The Milky Way reference is 0°.', 'The swarm crosses at ±90°.'], 897, 576, 315, 19, 28,
    {color: '#56575e'});

  slide = add('recreated', 'Archive reconstruction of the four panels',
    'results/experiment-report/recreated-four-panels.png, four-panel-reproduction.csv and four-panel-animal-headings.csv. The reconstruction retains the archived 90% flying-time rule and requires at least two qualifying B presentations. One circular bearing per eligible moth within each panel. The sample sizes differ from the original screenshot.', C.paper);
  txt(slide, slide.title, 64, 43, 1152, 46, {font: serif, color: C.ink});
  im(slide, path.join(report, 'experiment-report', 'recreated-four-panels.png'),
    70, 116, 643.5, 544, 'Four polar plots rebuilt from qualifying archive headings');
  txt(slide, 'Mean shift and sample size', 760, 178, 441, 29, {font: serif, color: C.ink});
  for (const [index, group] of inputs.groups.entries()) {
    const y = 243 + index * 75;
    const color = group.wing === 'Static' ? C.darkSky : C.darkGold;
    txt(slide, group.side + ' · ' + group.wing.toLowerCase(), 761, y + 8, 200, 21, {color: C.ink});
    txt(slide, `${signed(group.mean)}°`, 964, y, 126, 35, {font: serif, color, align: 'right'});
    txt(slide, `n = ${group.n}`, 1112, y + 10, 106, 20, {color: C.ink, align: 'right'});
    line(slide, 763, y + 53, 1218, y + 53, '#d7cfc2');
  }
  lines(slide, ['At least two qualifying swarm presentations', 'with ≥90% flying time in each.'], 763, 567, 459, 20, 29,
    {color: '#535861'});

  slide = add('lighting', 'Acquisition lighting',
    'cinema/lighting-evidence.json and work/lighting-pilot captures. Directional intensity 0.1 is read from the ABCD Unity 6000.3.25f1 packed scene level6. The earlier tracked Unity scene at 78c7ee0e serialized intensity 1.0. Both examples use the same camera, recorded pose and verified sky asset. Luminance-like numbers are BT.709-weighted RGB code values, not photometry. No per-pixel physical acquisition or LED scanout recording is available.');
  heading(slide, 'Archive rendering evidence', slide.title);
  txt(slide, 'Earlier Git scene · 1.0', 65, 158, 565, 25);
  txt(slide, 'Archived player · 0.1', 665, 158, 550, 25);
  im(slide, pilot('flap-right', 'forward'), 65, 198, 550, 309.375, 'Forward view replayed with earlier scene lighting');
  im(slide, pilot('flap-right', 'historical-forward'), 665, 198, 550, 309.375,
    'Same forward view replayed with the archived directional light intensity');
  const camera = lighting.cases.find(row => row.case === 'flap-right').pilot_rgb_code_comparison;
  const rgb = face => `${camera[face].camera_only_median.toFixed(1)} → ${camera[face].archived_light_median.toFixed(1)}`;
  txt(slide, `Forward face median  ${rgb('F')}`, 65, 549, 560, 24, {color: C.swarm});
  txt(slide, `Upward face median  ${rgb('U')}`, 665, 549, 560, 24, {color: C.sky});
  base(slide, 'Identical pose, camera and sky at 162 s. Values are 8-bit RGB codes. The up face is pixel-identical.');

  slide = add('faces', 'Six native-resolution LED faces',
    'Each archived camera feed is reconstructed to 64 × 64 pixels in DFRBLU order. These nearest-neighbor displays show the archived target resolution and restored lighting. Matched sky and right-flapping are presentation 7072 and 7073 at 162 seconds. Right-static is presentation 1375 at its own representative time. These are replay captures, with reconstructed wing phase.');
  heading(slide, 'Archive rendering evidence', slide.title);
  const faces = ['Down', 'Front', 'Right', 'Back', 'Left', 'Up'];
  faces.forEach((face, index) => txt(slide, face, 355 + 142 * index, 151, 142, 18, {align: 'center', color: C.soft}));
  const captures = [
    ['sky-matched', 'Milky Way only', 'ID261 · 162 s'],
    ['flap-right', 'Rightward · flapping', 'ID261 · 162 s'],
    ['static-right', 'Rightward · static', 'Presentation 1375 · 105 s'],
  ];
  captures.forEach(([key, label, detail], index) => {
    const y = 181 + 151 * index;
    txt(slide, label, 66, y + 32, 280, 24);
    txt(slide, detail, 66, y + 70, 280, 19, {color: C.soft});
    im(slide, led(key), 355, y, 852, 142, label + ' replay in native six-face order');
  });
  base(slide, 'Each face is 64 × 64 source pixels, shown enlarged. The apparatus used six views around the moth.');

  slide = add('landmarks', 'Landmark and panorama trials',
    'Archived configurations 246cd31e9e (Gainsweep TwoTreesBogong DecisionConfig, two trees at ±25°), 1fe84d6913 (choice_skybox with Photosphere/pano.jpg), and ddcc8aac01 (choice_skybox with Photosphere/pano_dark.jpg). Both panorama crops are from the archived DarkPano build StreamingAssets/Photosphere. The left panel is a schematic of the archived landmark angles. Positive flight, flight screen, and straight-bearing counts use rig recordings, deduplicated within each configuration.');
  heading(slide, 'Early experiments · 1–4 October', slide.title);
  ['Two tree cues', 'Bright panorama', 'Dark panorama'].forEach((label, i) =>
    txt(slide, label, 66 + i * 386, 175, 355, 30, {font: serif}));
  const focal = [238, 427];
  line(slide, focal[0], 263, focal[0], focal[1], C.line, 1);
  for (const sign of [-1, 1]) {
    const theta = sign * 25 * Math.PI / 180;
    const [x, y] = [focal[0] + 149 * Math.sin(theta), focal[1] - 149 * Math.cos(theta)];
    line(slide, focal[0], focal[1], x, y, C.sky, 2);
    shape(slide, [[x, y - 64], [x + 20, y - 33], [x + 12, y - 33], [x + 28, y - 10],
      [x + 4, y - 10], [x + 4, y], [x - 4, y], [x - 4, y - 10], [x - 28, y - 10],
      [x - 12, y - 33], [x - 20, y - 33]], 'none', 0, C.still, undefined, true, 'Landmark cue');
    txt(slide, `${signed(sign * 25, 0)}°`, x + sign * 30 - 33, y + 34, 66, 22,
      {align: 'center', color: C.sky});
  }
  circle(slide, focal[0], focal[1], 6, C.paper);
  txt(slide, 'Focal rig', 165, 450, 146, 19, {color: C.soft, align: 'center'});
  im(slide, path.join(work, 'appendix-bright-panorama.png'), 452, 221, 358, 233.4, 'Crop of the archived bright panorama asset');
  im(slide, path.join(work, 'appendix-dark-panorama.png'), 838, 221, 358, 233.4, 'Crop of the archived dark panorama asset');
  const landmark = ['246cd31e9e', '1fe84d6913', 'ddcc8aac01'].map(key => byID.get(key));
  landmark.forEach((row, i) => {
    const x = 68 + i * 386;
    txt(slide, i ? 'Archived panorama asset' : 'Archived configuration schematic', x, 485, 365, 18, {color: C.soft});
    lines(slide, [`${pair(row.flew, row.flight_evaluable)} flew`,
      `${pair(row.straight, row.flight_pass)} straight after flight screen`], x, 535, 375, 22, 37);
  });
  base(slide, 'Straight bearings require ≥90% flying time and circular resultant length R ≥ 0.50.');

  slide = add('dots', 'Fixed-angular dot swarms',
    'Representative archive configurations 092523087f and 2d1db39e6f, presentations 20585 and 19476. Curves are pose yaw from the corresponding capture packets at phase times 15–20 s, wrapped relative to the apparatus coordinate zero. The selected populations lack a linked per-frame position stream. Fixed angular dot diameter is 2°. The setups also differ in sky, offset, and volume.');
  heading(slide, 'Early experiments · 7–10 October', slide.title);
  const dots = [
    ['angular-100', '092523087f', '100 dots · aligned', 'Milky Way present', '10 × 10 × 10 m spawn volume'],
    ['angular-64', '2d1db39e6f', '64 dots · leftward', 'Uniform sky', '120 × 40 × 120 m spawn volume'],
  ];
  dots.forEach(([key, id, label, sky, volume], i) => {
    const x = 70 + 590 * i;
    const q = byID.get(id);
    txt(slide, label, x, 163, 554, 34, {font: serif});
    lines(slide, [sky, volume], x, 212, 548, 22, 31, {color: C.soft});
    txt(slide, 'Recorded apparatus yaw', x, 285, 534, 21, {color: C.sky});
    const at = seconds => x + 61 + (seconds - 15) * 96;
    const yaw = angle => 421 - angle;
    for (const tick of [-90, 0, 90]) {
      line(slide, at(15), yaw(tick), at(20), yaw(tick), tick === 0 ? C.muted : C.faint);
      txt(slide, signed(tick, 0) + '°', x, yaw(tick) - 10, 48, 17, {color: C.soft, align: 'right'});
    }
    for (const seconds of [15, 16, 17, 18, 19, 20]) {
      line(slide, at(seconds), yaw(-90), at(seconds), yaw(-90) + 6, C.muted);
      txt(slide, seconds, at(seconds) - 22, 526, 44, 16, {color: C.soft, align: 'center'});
    }
    shape(slide, packets[key].yaw.map(([seconds, angle]) => [at(seconds), yaw(angle)]), C.sky, 2.4, 'none',
      undefined, false, 'Recorded apparatus yaw at phase time');
    txt(slide, 'Seconds after onset', x + 63, 552, 474, 17, {color: C.soft, align: 'center'});
    lines(slide, [`${pair(q.flew, q.flight_evaluable)} flew`,
      `${pair(q.straight, q.flight_pass)} straight after flight screen`], x, 590, 557, 19, 27);
  });
  line(slide, 640, 163, 640, 632);
  base(slide, 'The dots held a constant 2° apparent diameter. The two configurations changed several cues together.');

  slide = add('replay', 'Field-track playback',
    'The archived authored field data were selwyn-oct7-unity.csv. The sky-present plot combines the source field tracks and recorded rig pose, with opening anchoring reconstructed. The uniform-sky plot uses recorded simulated-agent positions. Amber dots are X/Z positions from half-second packet samples, restricted to the displayed viewport. Lines depict the focal rig path. Coordinates use the same metre scale and are relative to each excerpt’s first rig position. Eligibility and mean alignment values are from results/research-report/supplement/tables/recorded-replay-summary.csv, a separate build-verified playback screen.');
  heading(slide, 'Early experiments · 11 October', slide.title);
  const replays = [
    ['field-replay-mw', 'Milky Way present', ['Field tracks', '+ recorded rig'], '38 of 64 blocks · 10 rigs', '+0.073'],
    ['recorded-replay', 'Uniform sky', ['Logged virtual', 'agent positions'], '7 of 28 blocks · 7 rigs', '+0.079'],
  ];
  replays.forEach(([key, label, provenance, sample, alignment], i) => {
    const x = 64 + i * 593;
    const packet = packets[key];
    txt(slide, label, x, 160, 543, 30);
    txt(slide, `${packet.start.toFixed(1)}–${packet.end.toFixed(1)} s after onset`, x, 206, 347, 19, {color: C.soft});
    const coordinate = ([xx, zz]) => [x + 170 + xx * 4, 385 - zz * 4];
    rect(slide, x, 252, 340, 266, '#131821');
    line(slide, x + 10, 385, x + 330, 385, C.faint);
    line(slide, x + 170, 265, x + 170, 506, C.faint);
    txt(slide, '+Z', x + 153, 233, 34, 15, {color: C.soft, align: 'center'});
    txt(slide, '+X', x + 304, 393, 32, 15, {color: C.soft});
    for (const agent of packet.agents) {
      if (Math.abs(agent[0]) > 41 || Math.abs(agent[1]) > 32) continue;
      const [px, py] = coordinate(agent);
      circle(slide, px, py, i ? 2.15 : 3.3, C.swarm);
    }
    const trajectory = packet.pose.map(coordinate);
    shape(slide, trajectory, C.sky, 2.65, 'none', undefined, false, 'Recorded focal rig trajectory');
    circle(slide, ...trajectory[0], 4.7, C.bg, C.sky, 1.7);
    circle(slide, ...trajectory.at(-1), 4, C.sky);
    line(slide, x + 279, 490, x + 319, 490, C.paper, 1.6);
    txt(slide, '10 m', x + 273, 495, 52, 15, {color: C.soft, align: 'center'});
    lines(slide, provenance, x + 361, 256, 190, 21, 31, {color: C.soft});
    txt(slide, alignment, x + 359, 398, 188, 43, {font: serif, color: C.swarm});
    lines(slide, ['Mean alignment', 'across eligible blocks'], x + 362, 453, 187, 17, 23, {color: C.soft});
    txt(slide, sample, x, 552, 545, 22);
  });
  line(slide, 66, 614, 92, 614, C.sky, 2.6);
  txt(slide, 'Focal rig path', 101, 604, 150, 18, {color: C.sky});
  circle(slide, 259, 615, 3.5, C.swarm);
  txt(slide, 'Agent positions every 0.5 s', 272, 604, 352, 18, {color: C.swarm});
  base(slide, 'Overhead apparatus X/Z plane, centred on each clip’s starting pose. Alignment is a unitless heading projection.');

  slide = add('density', 'Rightward swarm density comparison',
    'Configurations 03a10a5913 and 9ac8b43cf2 preserve a 64 m³ spawn volume, 30 Hz wingbeats and the same +90° approach under the Milky Way. Supplementary comparison uses flight-weighted within-phase vectors and a separate eligibility screen. Effect +0.041 with night-resampled 95% interval −0.031 to +0.112. The 150-agent aligned condition c97ccb2f56 is a different approach direction.');
  heading(slide, '30 Hz flapping · Milky Way present', slide.title);
  const density = [
    ['flap-right', '03a10a5913', '150 agents', '2.34 agents/m³'],
    ['reduced', '9ac8b43cf2', '75 agents', '1.17 agents/m³'],
  ];
  density.forEach(([key, id, label, detail], i) => {
    const x = 64 + i * 600;
    const q = byID.get(id);
    txt(slide, label, x, 174, 540, 46, {font: serif});
    txt(slide, detail, x, 236, 540, 22, {color: C.soft});
    im(slide, led(key), x, 288, 550, 91.67, label + ' rightward swarm through the native-resolution faces');
    txt(slide, `${q.rig_recordings} rig recordings · ${q.plausible_presentations} bouts`, x, 410, 550, 21);
  });
  line(slide, 64, 472, 1215, 472);
  txt(slide, '+0.041', 65, 499, 380, 61, {font: serif, color: C.swarm});
  lines(slide, ['Higher minus lower density in cue projection', '95% night-resampled interval −0.031 to +0.112'],
    489, 507, 710, 24, 43);
  base(slide, 'The estimate uses the time-averaged heading projection after subtracting the sky-only baseline.');

  slide = add('swarm-only', 'Swarm presentations under a uniform sky',
    'C phases in the four 150-agent configurations follow the sky-plus-swarm B phase. The sky texture is absent while a virtual swarm remains visible. IDs c831c5cf10, 1076973303, f59b183bb3, d9faa308e4. Rig counts are for this phase, not fresh or randomized treatment assignments.');
  heading(slide, '150 agents · C phases', slide.title);
  [
    ['swarm-only', 'c831c5cf10', 'Right · flapping'],
    ['swarm-only-left-flap', '1076973303', 'Left · flapping'],
    ['swarm-only-right-static', 'f59b183bb3', 'Right · static'],
    ['swarm-only-left-static', 'd9faa308e4', 'Left · static'],
  ].forEach(([key, id, label], i) => {
    const x = 64 + (i % 2) * 594;
    const y = 173 + Math.floor(i / 2) * 222;
    const row = byID.get(id);
    txt(slide, label, x, y, 551, 29, {font: serif});
    im(slide, led(key), x, y + 51, 548, 91.33, label + ' swarm shown across six apparatus faces');
    txt(slide, `${row.rig_recordings} rigs · ${pair(row.flew, row.flight_evaluable)} flew · ${pair(row.straight, row.flight_pass)} straight`,
      x, y + 165, 549, 19, {color: C.soft});
  });
  base(slide, 'Every C phase followed an exposure to the same swarm with the Milky Way visible.');

  slide = add('holds', 'Late turns, cue holding and returns',
    'results/research-report/supplement/tables/moth-turn-hold-return.csv. A late turn starts at or after 60 s and moves from 45–150° away into ±30° of the real or hypothetical target, with at least 15° rotation toward it and resultant length ≥0.50. Matched windows compare the same rig and recorded presentation pair between 60 and 225 s. A confirmed return requires a departure from the target and rotation back within 30° of the pre-turn heading. An unreadable interval or end of matched period right-censors follow-up. These cells use first confirmed event per arm for holds and returns.');
  heading(slide, 'Remaining in the programmed sector', slide.title);
  const holdRows = [
    ['Stimulus', 'Turn · sky', 'Turn · swarm', 'Hold · sky', 'Hold · swarm', 'Return · sky', 'Return · swarm'],
    ...inputs.groups.map(group => {
      const event = group.event;
      return [
        group.side + ' · ' + group.wing.toLowerCase(),
        pair(event.sky_turned, event.matched_units),
        pair(event.swarm_turned, event.matched_units),
        pair(event.sky_hold30, event.sky_hold30_evaluable),
        pair(event.swarm_hold30, event.swarm_hold30_evaluable),
        pair(event.sky_returns60, event.sky_return60_evaluable),
        pair(event.swarm_returns60, event.swarm_return60_evaluable),
      ];
    }),
  ];
  table(slide, 177, holdRows, [226, 154, 154, 154, 154, 154, 156], 53, 20);
  lines(slide, ['Turn = at least one matched late turn. Hold = another ≥30 s within the cue sector.',
    'Return = back toward the pre-turn heading within 60 s. Follow-up determines each denominator.'],
    65, 476, 1150, 20, 32, {color: C.soft});
  txt(slide, 'Median additional confirmed hold was 0 s under sky alone and with the swarm.', 64, 567, 1152, 29, {font: serif});
  base(slide, 'Holds were measured in 15 s windows. A partial window is unresolved.');

  slide = add('filter', 'Selection of clearer sky bearings',
    'results/research-report/flip/staged-decomposition.csv and supplementary filter analysis. The estimates are equal-side flapping-minus-static differences in swarm orientation minus measured A-phase drift, measured as signed directional projections. The ordered decomposition is descriptive and does not isolate a causal mechanism. All 17 nights retained observations. The strict screen requires R ≥0.20 in each A half. Both halves can separately be straight and still point in different directions.');
  heading(slide, 'Sensitivity of the 150-agent comparison', slide.title);
  const stages = ['broad', 'night_reweight', 'moth_selection', 'strict'];
  const stageNames = ['Broad screen', 'Reweight the same nights', 'Keep selected moths and all their trials', 'Keep their clearer trials'];
  const projected = novelty.filter(row => row.side === 'Both sides' && row.outcome === 'adjusted_half_mean');
  const sx = value => 904 + value * 488;
  line(slide, sx(0), 180, sx(0), 525, C.muted, 1.3);
  stages.forEach((stage, i) => {
    const q = projected.find(row => row.stage === stage);
    const y = 224 + i * 83;
    const color = i === 3 ? C.sky : C.swarm;
    txt(slide, stageNames[i], 64, y - 15, 537, 24);
    line(slide, sx(q.lo95), y, sx(q.hi95), y, color, 3);
    line(slide, sx(q.lo95), y - 7, sx(q.lo95), y + 7, color, 2);
    line(slide, sx(q.hi95), y - 7, sx(q.hi95), y + 7, color, 2);
    circle(slide, sx(q.estimate), y, 6, color);
    txt(slide, signed(q.estimate, 3), 1100, y - 15, 115, 25, {font: serif, color, align: 'right'});
  });
  [-.4, -.2, 0, .2, .4].forEach(value => txt(slide, signed(value, 1), sx(value) - 25, 532, 50, 17,
    {align: 'center', color: C.soft}));
  txt(slide, 'Flapping minus static after subtracting sky drift', 630, 572, 580, 21, {color: C.soft});
  base(slide, 'All 17 nights survived. Points and intervals use the same unitless heading projection.');

  slide = add('leave-night', 'Leaving out one recording night',
    'results/research-report/flip/leave-one-night-out-adjusted.csv. Both sides equally weighted. For each point, omit that night and re-estimate the A-drift-adjusted, flapping-minus-static projection. Values are sensitivity checks, not independent replications. Treatments were not interleaved within any night.');
  heading(slide, '150 agents · 16 nights per fit', slide.title);
  const [colNames, ...sourceLines] = fs.readFileSync(path.join(research, 'flip', 'leave-one-night-out-adjusted.csv'), 'utf8')
    .trim().split(/\r?\n/).map(row => row.split(','));
  const leave = sourceLines.map(row => Object.fromEntries(colNames.map((name, i) => [name, row[i]])))
    .filter(row => row.outcome === 'adjusted_half_mean');
  const nights = [...new Set(leave.map(row => row.omitted_night))].sort();
  const nx = index => 130 + index * 65.5;
  const ny = estimate => 345 - estimate * 525;
  txt(slide, 'Flapping minus static after subtracting sky drift', 65, 172, 570, 20, {color: C.soft});
  [-.4, -.2, 0, .2].forEach(value => {
    line(slide, nx(0), ny(value), nx(nights.length - 1), ny(value), value ? C.faint : C.muted);
    txt(slide, signed(value, 1), 54, ny(value) - 10, 61, 17, {color: C.soft, align: 'right'});
  });
  for (const [sample, color, legendX, label] of [
    ['broad', C.swarm, 728, 'Broad screen'], ['strict', C.sky, 940, 'Both sky halves R ≥0.20'],
  ]) {
    const points = nights.map((night, i) =>
      [nx(i), ny(+leave.find(row => row.sample === sample && row.omitted_night === night).estimate)]);
    shape(slide, points, color, 2);
    points.forEach(([x, yy]) => circle(slide, x, yy, 4.5, color));
    circle(slide, legendX, 183, 5, color);
    txt(slide, label, legendX + 18, 172, 245, 20, {color});
  }
  nights.forEach((night, i) => txt(slide, dateSpan(night, night), nx(i) - 28, 580, 56, 16,
    {align: 'center', color: C.soft}));
  txt(slide, 'Omitted night (month/day)', 453, 616, 356, 18, {align: 'center', color: C.soft});
  base(slide, 'The broad and stricter screens gave opposite signs after every single-night omission.');

  const configurationRows = inputs.config.map(q => ({
    ...q, first: chronology.get(q.configuration_id)?.first_eligible_night,
    last: chronology.get(q.configuration_id)?.last_eligible_night,
  })).sort((a, b) => (a.first ?? '').localeCompare(b.first ?? '') || a.block.localeCompare(b.block) ||
    a.label.localeCompare(b.label) || a.configuration_id.localeCompare(b.configuration_id));
  const ledgerHeader = ['Config ID', 'Condition', 'Phase', 'Nights', 'Rigs', 'Bouts', 'Flew', 'Straight', 'Changed', 'Toward cue'];
  for (let first = 0; first < configurationRows.length; first += 10) {
    const chunk = configurationRows.slice(first, first + 10);
    slide = add('ledger-' + (first / 10 + 1), 'Eligible configuration ledger',
      'Source figures/verified-configurations.json and cinema/study.json chronology, which summarize results/experiment-report/configuration-summary.csv and the archive configuration chronology. Includes all 38 effective configurations with at least one plausible presentation. Bouts exclude unsuitable records. Rig counts are distinct recording units within each configuration, and can recur across rows. Counts for each outcome mean at least one bout meets that criterion within a rig recording. Straight means at least 90% flight and R ≥0.50. Changed means a ≥20° difference between stable paired baseline and exposure headings. Toward means angular distance to the known cue shrank ≥20° in that subset. An em dash marks no evaluable denominator.');
    heading(slide, `Configurations ${first + 1}–${first + chunk.length} of ${configurationRows.length} · 2026`, slide.title);
    table(slide, 158, [ledgerHeader, ...chunk.map(q => [
      q.configuration_id, shortLabel(q.label), q.block, dateSpan(q.first, q.last),
      q.rig_recordings, q.plausible_presentations, pair(q.flew, q.flight_evaluable),
      pair(q.straight, q.flight_pass), pair(q.changed, q.stable_pair), pair(q.toward, q.has_known_cue),
    ])], [126, 283, 140, 123, 58, 68, 87, 87, 91, 89], 36, 16);
    lines(slide, [
      'Flew / evaluable rigs. Straight / rigs passing ≥90% flight. Straight also requires R ≥0.50.',
      'Changed ≥20° / rigs with a stable pair. Toward ≥20° / stable pairs with a known cue.',
      'Counts are rig recordings with at least one qualifying bout. Dates are month/day. Rows share rigs.',
    ], 64, 610, 1152, 18, 28, {color: C.soft});
  }
  return scenes;
}
