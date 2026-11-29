import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import assert from 'node:assert/strict';
const url = process.env.GAMESHOW_TEST_URL ?? 'http://127.0.0.1:5147';
const connect = (role) => new HubConnectionBuilder().withUrl(`${url}/hubs/${role}`).configureLogging(LogLevel.Error).build();
const host = connect('host');
const publicClient = connect('contestant');
let hostState, publicState;
async function waitFor(predicate) {
  for (let i = 0; i < 100; i++) { if (predicate()) return; await new Promise(resolve => setTimeout(resolve, 20)); }
  throw new Error('Timed out waiting for snapshot');
}
host.on('Snapshot', s => { hostState = s; });
publicClient.on('Snapshot', s => { publicState = s; });
try {
  await host.start();
  await publicClient.start();
  await waitFor(() => publicState && hostState);
  assert.equal(publicState.stage, 'Welcome');
  assert.equal(hostState.canUndo, false);
  assert.equal('canUndo' in publicState, false);
  await host.invoke('AdjustScore', 'online', 7);
  await waitFor(() => publicState.teams[0].score === 7);
  assert.equal(publicState.teams[0].score, 7);
  await host.invoke('SetStage', 'ActiveGame');
  await waitFor(() => publicState.stage === 'ActiveGame');
  assert.equal(publicState.stage, 'ActiveGame');
  await assert.rejects(publicClient.invoke('AdjustScore', 'online', 100));
  await assert.rejects(host.invoke('AdjustScore', 'missing', 1));
  await publicClient.stop();
  await host.invoke('AdjustScore', 'online', 3);
  await publicClient.start();
  await waitFor(() => publicState.teams[0].score === 10);
  assert.equal(publicState.teams[0].score, 10);
  await host.invoke('Undo');
  await waitFor(() => publicState.teams[0].score === 7);
  assert.equal(publicState.teams[0].score, 7);
  console.log('SignalR integration checks passed.');
} finally {
  await host.stop();
  await publicClient.stop();
}
