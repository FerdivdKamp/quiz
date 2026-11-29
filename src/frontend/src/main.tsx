import { useEffect, useState } from 'react';
import { createRoot } from 'react-dom/client';
import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import './style.css';

type Team = { id: string; name: string; color: string; score: number };
type Feud = { round: number; totalRounds: number; phase: string; question: string | null; multiplier: number; maxStrikes: number; activeTeam: string | null; strikes: number; pool: number; winner: string | null; awarded: boolean; answers: { rank: number; text: string | null; points: number | null }[] };
type Session = { teams: Team[]; stage: string; feud: Feud };
type HostState = { session: Session; canUndo: boolean; feud: { question: string; answers: { id: string; text: string; points: number; revealed: boolean }[] } };
const label = (s: string) => s.replace(/([a-z])([A-Z])/g, '$1 $2');
function Screen({ host }: { host: boolean }) {
  const [status, setStatus] = useState('Connecting');
  const [snapshot, setSnapshot] = useState<Session | null>(null);
  const [privateState, setPrivateState] = useState<HostState | null>(null);
  const [error, setError] = useState('');
  const [connection] = useState(() => new HubConnectionBuilder().withUrl(`/hubs/${host ? 'host' : 'contestant'}`).withAutomaticReconnect({ nextRetryDelayInMilliseconds: () => 2000 }).configureLogging(LogLevel.Warning).build());
  useEffect(() => {
    let stopped = false; let timer: ReturnType<typeof setTimeout> | undefined;
    connection.on('Snapshot', (value: Session | HostState) => { if ('session' in value) { setSnapshot(value.session); setPrivateState(value); } else setSnapshot(value); });
    connection.onreconnecting(() => setStatus('Reconnecting'));
    connection.onreconnected(() => { setStatus('Connected'); setError(''); });
    connection.onclose(() => { if (!stopped) { setStatus('Disconnected'); timer = setTimeout(start, 2000); } });
    async function start() { if (stopped) return; try { await connection.start(); if (!stopped) setStatus('Connected'); } catch { if (!stopped) timer = setTimeout(start, 2000); } }
    void start(); return () => { stopped = true; if (timer) clearTimeout(timer); connection.off('Snapshot'); void connection.stop(); };
  }, [connection]);
  async function command(method: string, ...args: (string | number)[]) { try { setError(''); await connection.invoke(method, ...args); } catch (e) { setError(e instanceof Error ? e.message : 'Action failed'); } }
  const board = snapshot?.feud; const enabled = status === 'Connected';
  return <main className="game-screen"><p className="eyebrow">Christmas Gameshow</p><h1>Family Feud</h1><p className="status" role="status">{status}</p>
  {snapshot && board ? <><p className="stage">Round {board.round} / {board.totalRounds} ? {label(board.phase)} ? ?{board.multiplier}</p>
    <h2 className="question">{board.question ?? 'Get ready for the next question'}</h2>
    <div className="round-pool"><span>ROUND POINTS</span><strong>{board.pool}</strong></div>
    <div className="answer-board">{board.answers.map(a => <div className={'answer-tile ' + (a.text ? 'revealed' : '')} key={a.rank}><b>{a.rank}</b><span>{a.text ?? '??????'}</span>{a.points !== null && <strong>{a.points}</strong>}</div>)}</div>
    <div className="strikes" aria-label={`${board.strikes} strikes`}>{Array.from({length: board.maxStrikes}, (_, i) => <span key={i} className={i < board.strikes ? 'hit' : ''}>?</span>)}</div>
    {board.phase === 'Steal' && <p className="announcement">STEAL OPPORTUNITY!</p>}
    {board.winner && <p className="announcement">{snapshot.teams.find(t => t.id === board.winner)?.name} wins the round{board.awarded ? '!' : ' ? ready to award'}</p>}
    <div className="teams">{snapshot.teams.map(team => <section className={'team ' + (board.activeTeam === team.id ? 'active' : '')} key={team.id} style={{ borderColor: team.color }}><h3>{team.name}</h3><strong>{team.score}</strong>{host && <div className="actions"><button disabled={!enabled} onClick={() => void command('AdjustScore', team.id, -1)}>?1</button><button disabled={!enabled} onClick={() => void command('AdjustScore', team.id, 1)}>+1</button></div>}</section>)}</div>
    {host && privateState && <section className="host-controls"><h2>Round controls</h2><p><b>Question:</b> {privateState.feud.question}</p><p>Active team: {snapshot.teams.find(t => t.id === board.activeTeam)?.name ?? 'Not selected'} ? Strikes: {board.strikes}/{board.maxStrikes}</p>
    {board.phase === 'Introduction' && <button disabled={!enabled} onClick={() => void command('RevealQuestion')}>Reveal question</button>}
    {board.phase === 'FaceOff' && <div><p>Select face-off winner:</p>{snapshot.teams.map(t => <button key={t.id} disabled={!enabled} onClick={() => void command('SelectTeam', t.id)}>{t.name}</button>)}</div>}
    <p>{board.phase === 'Steal' ? 'Select an answer for a successful steal:' : 'Answers:'}</p><div className="host-answers">{privateState.feud.answers.map(a => <button key={a.id} disabled={!enabled || a.revealed || !['Guessing', 'Steal'].includes(board.phase)} onClick={() => void command(board.phase === 'Steal' ? 'StealSuccess' : 'RevealAnswer', a.id)}>{a.text} ? {a.points}{a.revealed ? ' ?' : ''}</button>)}</div>
    {board.phase === 'Guessing' && <button className="danger" disabled={!enabled} onClick={() => void command('Strike')}>Incorrect answer ?</button>}
    {['Guessing', 'Steal'].includes(board.phase) && <button disabled={!enabled || board.strikes === 0} onClick={() => void command('RemoveStrike')}>Remove strike</button>}
    {board.phase === 'Steal' && <button className="danger" disabled={!enabled} onClick={() => void command('StealFailure')}>Steal unsuccessful</button>}
    {board.phase === 'Result' && <><button disabled={!enabled} onClick={() => void command('RevealRemaining')}>Reveal remaining answers</button><button disabled={!enabled || board.awarded} onClick={() => void command('AwardRound')}>Award {board.pool * board.multiplier} points</button><button disabled={!enabled || !board.awarded || board.round >= board.totalRounds} onClick={() => void command('NextRound')}>Next round</button>{!board.awarded && <details><summary>Override winner</summary>{snapshot.teams.map(t => <button key={t.id} disabled={!enabled} onClick={() => void command('OverrideWinner', t.id)}>{t.name}</button>)}</details>}</>}
    <div><button disabled={!enabled || !privateState.canUndo} onClick={() => void command('Undo')}>Undo last action</button></div></section>}
    {error && <p role="alert">{error}</p>}
  </> : <p>Waiting for the current session?</p>}<a href="/">Back to screen selection</a></main>;
}
function App() { const path = window.location.pathname.replace(/\/$/, ''); if (path === '/host' || path === '/contestant') return <Screen host={path === '/host'} />; return <main><p className="eyebrow">A family Christmas production</p><h1>Christmas Gameshow</h1><p>Choose a screen to get started.</p><nav><a href="/host">Host screen</a><a href="/contestant">Contestant screen</a></nav></main>; }
createRoot(document.getElementById('root')!).render(<App />);
