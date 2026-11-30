import { spawn } from 'node:child_process';
import { mkdtemp, readFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';
import assert from 'node:assert/strict';
import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr';

const save = join(await mkdtemp(join(tmpdir(), 'gameshow-test-')), 'session.json');
const url = 'http://127.0.0.1:5148';
const dll = resolve('../backend/Gameshow.Api/bin/Debug/net10.0/Gameshow.Api.dll');
let server;
async function start() {
  server = spawn('dotnet', [dll, '--urls', url], { env: { ...process.env, Gameshow__SavePath: save }, stdio: 'ignore' });
  for (let i = 0; i < 100; i++) {
    if (server.exitCode !== null) throw new Error('Server exited during startup');
    try { await fetch(url); return; } catch {}
    await new Promise(r => setTimeout(r, 100));
  }
  throw new Error('Server did not start');
}
async function stop() { if (server && server.exitCode === null) { server.kill(); await new Promise(r => server.once('exit', r)); } }
async function waitFor(predicate) { for (let i = 0; i < 100; i++) { if (predicate()) return; await new Promise(r => setTimeout(r, 20)); } throw new Error('Timed out waiting for state'); }
async function connect(role) {
  const connection = new HubConnectionBuilder().withUrl(`${url}/hubs/${role}`).configureLogging(LogLevel.Error).build();
  let snapshot; const events = [];
  connection.on('Snapshot', value => { snapshot = value; });
  connection.on('Presentation', value => { events.push(value); });
  await connection.start();
  for (let i = 0; !snapshot && i < 100; i++) await new Promise(r => setTimeout(r, 20));
  return { connection, get snapshot() { return snapshot; }, events };
}
try {
  await start();
  let host = await connect('host'); let audience = await connect('contestant');
  await host.connection.invoke('RevealQuestion');
  await host.connection.invoke('SelectTeam', 'online');
  await host.connection.invoke('RevealAnswer', 'baubles');
  await host.connection.invoke('AdjustScore', 'online', 7);
  assert.deepEqual(audience.events, ['RevealQuestion', 'RevealAnswer']);
  assert.equal(JSON.stringify(audience.snapshot).includes('Lights'), false);
  await host.connection.stop(); await audience.connection.stop(); await stop();
  await start(); host = await connect('host'); audience = await connect('contestant');
  assert.equal(audience.snapshot.feud.pool, 35);
  assert.equal(audience.snapshot.teams[0].score, 7);
  assert.equal(host.snapshot.canUndo, true);
  assert.deepEqual(audience.events, []);
  await host.connection.invoke('Undo');
  assert.equal(audience.snapshot.teams[0].score, 0);
  await host.connection.stop(); await audience.connection.stop(); await stop();
  await start(); host = await connect('host');
  assert.equal(host.snapshot.session.teams[0].score, 0);
  assert.equal(host.snapshot.session.feud.pool, 35);
  assert.equal(JSON.parse(await readFile(save, 'utf8')).Actions.length, 3);
  await host.connection.invoke('SelectRound', 3);
  assert.equal(host.snapshot.session.feud.round, 3);
  assert.equal(host.snapshot.session.feud.pool, 0);
  await host.connection.stop(); await stop();
  await start(); host = await connect('host');
  assert.equal(host.snapshot.session.feud.round, 3);
  await host.connection.invoke('Undo');
  assert.equal(host.snapshot.session.feud.round, 1);
  assert.equal(host.snapshot.session.feud.pool, 35);
  await host.connection.invoke('SetStage', 'OverallScoreboard');
  assert.equal(host.snapshot.session.stage, 'OverallScoreboard');
  await host.connection.invoke('Undo');
  await host.connection.invoke('SelectFormat', 'jeopardy');
  audience = await connect('contestant');
  assert.equal(audience.snapshot.activeFormatId, 'jeopardy');
  assert.equal(JSON.stringify(audience.snapshot.jeopardy).includes('Snow'), false);
  assert.equal(JSON.stringify(audience.snapshot.jeopardy).includes('six-sided'), false);
  await host.connection.invoke('JeopardySelect', 'winter-100');
  await waitFor(() => audience.snapshot.jeopardy.current !== null);
  await waitFor(() => audience.events.includes('JeopardySelect'));
  assert.equal(audience.snapshot.jeopardy.current.answer, null);
  assert.equal(host.snapshot.jeopardy.answer, 'Snow');
  await host.connection.invoke('JeopardyIncorrect', 'online');
  await assert.rejects(host.connection.invoke('JeopardyIncorrect', 'online'));
  await host.connection.invoke('JeopardyCorrect', 'local');
  await waitFor(() => audience.snapshot.jeopardy.current?.answer === 'Snow');
  await waitFor(() => audience.events.includes('JeopardyCorrect'));
  assert.deepEqual(audience.events, ['JeopardySelect', 'JeopardyIncorrect', 'JeopardyCorrect']);
  assert.equal(audience.snapshot.teams[0].score, -100);
  assert.equal(audience.snapshot.teams[1].score, 100);
  assert.equal(audience.snapshot.jeopardy.current.answer, 'Snow');
  await host.connection.stop(); await audience.connection.stop(); await stop();
  await start(); host = await connect('host');
  audience = await connect('contestant');
  assert.deepEqual(audience.events, []);
  assert.equal(host.snapshot.session.activeFormatId, 'jeopardy');
  assert.equal(host.snapshot.session.teams[1].score, 100);
  await host.connection.invoke('Undo');
  assert.equal(host.snapshot.session.teams[1].score, 0);
  assert.equal(host.snapshot.session.jeopardy.current.answer, null);
  await host.connection.invoke('JeopardyReveal');
  await host.connection.invoke('JeopardyClose');
  await waitFor(() => audience.events.includes('JeopardyClose'));
  assert.deepEqual(audience.events, ['JeopardyReveal', 'JeopardyClose']);
  await host.connection.invoke('SelectFormat', 'family-feud');
  assert.equal(host.snapshot.session.feud.pool, 35);
  await host.connection.invoke('SelectFormat', 'trivia');
  await host.connection.invoke('TriviaConfigure', 1, 10, 30, 'online');
  await host.connection.invoke('TriviaRoll');
  await waitFor(() => audience.snapshot.trivia.phase === 'Question');
  const rolledColor = audience.snapshot.trivia.color;
  assert.equal(audience.snapshot.trivia.answer, null);
  assert.ok(host.snapshot.trivia.answer);
  await host.connection.stop(); await audience.connection.stop(); await stop();
  await start(); host = await connect('host'); audience = await connect('contestant');
  assert.equal(audience.snapshot.trivia.color, rolledColor);
  assert.equal(audience.snapshot.trivia.answer, null);
  await host.connection.invoke('TriviaCorrect');
  await waitFor(() => audience.snapshot.trivia.phase === 'Complete');
  assert.equal(audience.snapshot.trivia.winner, 'online');
  await host.connection.invoke('TriviaAward');
  assert.equal(host.snapshot.session.teams[0].score, -70);
  await assert.rejects(host.connection.invoke('TriviaAward'));
  await host.connection.stop(); await audience.connection.stop(); await stop();
  await start(); host = await connect('host'); audience = await connect('contestant');
  assert.equal(host.snapshot.session.trivia.awardedPoints, 30);
  await host.connection.invoke('Undo');
  assert.equal(host.snapshot.session.teams[0].score, -100);
  assert.equal(host.snapshot.session.trivia.awarded, false);
  await audience.connection.stop();
  await host.connection.stop();
  console.log('Persistence, restart, undo and transient event checks passed.');
} finally { await stop(); }

