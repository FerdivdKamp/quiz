import { useEffect, useState } from 'react';
import { createRoot } from 'react-dom/client';
import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import './style.css';

const path = window.location.pathname.replace(/\/$/, '') || '/';
const page = path === '/host' ? 'host' : path === '/contestant' ? 'contestant' : 'home';
type Team = { id: string; name: string; color: string; score: number };
type Session = { sessionId: string; stage: string; teams: Team[]; activeFormatId: string | null; activeRound: number | null };
type HostSession = { session: Session; canUndo: boolean };
const stages = ['Welcome', 'TeamIntroduction', 'GameshowIntroduction', 'RoundIntroduction', 'ActiveGame', 'RoundResults', 'OverallScoreboard', 'Intermission', 'FinalResults', 'WinnerCelebration'];
const label = (value: string) => value.replace(/([a-z])([A-Z])/g, '$1 $2');

function Screen({ host }: { host: boolean }) {
  const [status, setStatus] = useState('Connecting');
  const [snapshot, setSnapshot] = useState<Session | null>(null);
  const [canUndo, setCanUndo] = useState(false);
  const [error, setError] = useState('');
  const [connection] = useState(() => new HubConnectionBuilder().withUrl(`/hubs/${host ? 'host' : 'contestant'}`).withAutomaticReconnect({ nextRetryDelayInMilliseconds: () => 2000 }).configureLogging(LogLevel.Warning).build());

  useEffect(() => {
    let stopped = false;
    let timer: ReturnType<typeof setTimeout> | undefined;
    connection.on('Snapshot', (value: Session | HostSession) => {
      if ('session' in value) { setSnapshot(value.session); setCanUndo(value.canUndo); }
      else setSnapshot(value);
    });
    connection.onreconnecting(() => setStatus('Reconnecting'));
    connection.onreconnected(() => { setStatus('Connected'); setError(''); });
    connection.onclose(() => { if (!stopped) { setStatus('Disconnected'); timer = setTimeout(start, 2000); } });
    async function start() {
      if (stopped) return;
      try { await connection.start(); if (!stopped) setStatus('Connected'); }
      catch { if (!stopped) { setStatus('Connecting'); timer = setTimeout(start, 2000); } }
    }
    void start();
    return () => { stopped = true; if (timer) clearTimeout(timer); connection.off('Snapshot'); void connection.stop(); };
  }, [connection]);

  async function command(method: string, ...args: (string | number)[]) {
    try { setError(''); await connection.invoke(method, ...args); }
    catch { setError('Action failed. Check the connection and try again.'); }
  }
  return <main>
    <p className="eyebrow">A family Christmas production</p><h1>Christmas Gameshow</h1>
    <h2>{host ? 'Host screen' : 'Contestant screen'}</h2>
    <p className="status" role="status">{status}</p>
    {snapshot ? <>
      <p className="stage">{label(snapshot.stage)}</p>
      <div className="teams">{snapshot.teams.map(team => <section className="team" key={team.id} style={{ borderColor: team.color }}>
        <h3>{team.name}</h3><strong>{team.score}</strong>
        {host && <div className="actions"><button disabled={status !== 'Connected'} onClick={() => void command('AdjustScore', team.id, -1)}>?1</button><button disabled={status !== 'Connected'} onClick={() => void command('AdjustScore', team.id, 1)}>+1</button></div>}
      </section>)}</div>
      {host && <div className="controls"><label htmlFor="stage">Presentation stage</label><select id="stage" value={snapshot.stage} disabled={status !== 'Connected'} onChange={event => void command('SetStage', event.target.value)}>{stages.map(stage => <option key={stage} value={stage}>{label(stage)}</option>)}</select> <button disabled={status !== 'Connected' || !canUndo} onClick={() => void command('Undo')}>Undo</button></div>}
      {error && <p role="alert">{error}</p>}
      <p className="note">Family Feud and its questions are coming in a later step.</p>
    </> : <p>Waiting for the current session?</p>}
    <a href="/">Back to screen selection</a>
  </main>;
}
function App() {
  if (page !== 'home') return <Screen host={page === 'host'} />;
  return <main><p className="eyebrow">A family Christmas production</p><h1>Christmas Gameshow</h1><p>Choose a screen to get started.</p><nav><a href="/host">Host screen</a><a href="/contestant">Contestant screen</a></nav></main>;
}
createRoot(document.getElementById('root')!).render(<App />);
