import { useEffect, useRef, useState } from 'react';
import { createRoot } from 'react-dom/client';
import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import { jeopardySounds } from './games/jeopardy/sounds';
import TriviaView, { type Trivia } from './games/trivia/TriviaView';
import './style.css';

type Team = { id: string; name: string; color: string; score: number };
type Feud = { round: number; totalRounds: number; phase: string; question: string | null; multiplier: number; maxStrikes: number; activeTeam: string | null; strikes: number; pool: number; winner: string | null; awarded: boolean; answers: { rank: number; text: string | null; points: number | null }[] };
type Jeopardy = { categories: { name: string; clues: { id: string; value: number; used: boolean }[] }[]; current: { category: string; value: number; text: string; answer: string | null } | null; complete: boolean; attempted: string[] };
type Session = { teams: Team[]; stage: string; activeFormatId: string; feud: Feud; jeopardy: Jeopardy; trivia: Trivia };
type HostState = { session: Session; canUndo: boolean; feud: { question: string; answers: { id: string; text: string; points: number; revealed: boolean }[] }; jeopardy: { answer: string | null }; trivia: { answer: string | null } };
const label = (s: string) => s.replace(/([a-z])([A-Z])/g, '$1 $2');
function Screen({ host }: { host: boolean }) {
  const [status, setStatus] = useState('Connecting');
  const [snapshot, setSnapshot] = useState<Session | null>(null);
  const [privateState, setPrivateState] = useState<HostState | null>(null);
  const [error, setError] = useState('');
  const [recoveryRequired, setRecoveryRequired] = useState(false);
  const [unavailable, setUnavailable] = useState(false);
  const [selectedRound, setSelectedRound] = useState('1');
  const [audioEnabled, setAudioEnabled] = useState(false);
  const [volume, setVolume] = useState(0.5);
  const [cue, setCue] = useState<{ name: string; id: number; ranks: number[] } | null>(null);
  const previousBoard = useRef<Feud | null>(null);
  const newlyRevealed = useRef<number[]>([]);
  const audio = useRef<AudioContext | null>(null);
  const volumeRef = useRef(volume); volumeRef.current = volume;
  async function enableAudio() {
    try { const context = audio.current ?? new AudioContext(); audio.current = context; await context.resume(); setAudioEnabled(context.state === 'running'); }
    catch { setError('Audio could not be enabled on this device.'); }
  }
  function playCue(name: string) {
    const context = audio.current;
    if (!context || context.state !== 'running') return;
    const frequencies: Record<string, number[]> = { ...jeopardySounds, TriviaRoll: [330, 440, 550], TriviaCorrect: [523, 659, 784], TriviaIncorrect: [220, 165], TriviaAward: [392, 523, 659, 784], RevealQuestion: [440, 554, 659], RevealAnswer: [523, 659, 784], Strike: [180, 135], StealSuccess: [523, 659, 784, 1047], StealFailure: [220, 165], AwardRound: [392, 523, 659, 784], NextRound: [440, 554] };
    (frequencies[name] ?? []).forEach((frequency, i) => {
      const oscillator = context.createOscillator(); const gain = context.createGain();
      const start = context.currentTime + i * .12;
      oscillator.type = name === 'Strike' || name === 'JeopardyIncorrect' ? 'sawtooth' : 'sine'; oscillator.frequency.value = frequency;
      gain.gain.setValueAtTime(Math.max(.0001, volumeRef.current * .12), start); gain.gain.exponentialRampToValueAtTime(.0001, start + .22);
      oscillator.connect(gain); gain.connect(context.destination); oscillator.start(start); oscillator.stop(start + .22);
    });
  }
  const [connection] = useState(() => new HubConnectionBuilder().withUrl(`/hubs/${host ? 'host' : 'contestant'}`).withAutomaticReconnect({ nextRetryDelayInMilliseconds: () => 2000 }).configureLogging(LogLevel.Warning).build());
  useEffect(() => {
    let stopped = false; let timer: ReturnType<typeof setTimeout> | undefined;
    connection.on('Presentation', (name: string) => { setCue({ name, id: Date.now(), ranks: newlyRevealed.current }); if (host) playCue(name); });
    connection.on('RecoveryRequired', () => { setSnapshot(null); setPrivateState(null); setRecoveryRequired(true); });
    connection.on('SessionUnavailable', () => { setSnapshot(null); setUnavailable(true); });
    connection.on('Snapshot', (value: Session | HostState) => { setRecoveryRequired(false); setUnavailable(false); const next = 'session' in value ? value.session : value; const old = previousBoard.current; newlyRevealed.current = old && old.round === next.feud.round ? next.feud.answers.filter(a => a.text !== null && old.answers.find(b => b.rank === a.rank)?.text === null).map(a => a.rank) : []; previousBoard.current = next.feud; setSnapshot(next); if ('session' in value) setPrivateState(value); });
    connection.onreconnecting(() => setStatus('Reconnecting'));
    connection.onreconnected(() => { setStatus('Connected'); setError(''); });
    connection.onclose(() => { if (!stopped) { setStatus('Disconnected'); timer = setTimeout(start, 2000); } });
    async function start() { if (stopped) return; try { await connection.start(); if (!stopped) setStatus('Connected'); } catch { if (!stopped) timer = setTimeout(start, 2000); } }
    void start(); return () => { stopped = true; if (timer) clearTimeout(timer); connection.off('Snapshot'); connection.off('Presentation'); connection.off('RecoveryRequired'); connection.off('SessionUnavailable'); void connection.stop(); };
  }, [connection]);
  async function command(method: string, ...args: (string | number)[]) { try { setError(''); await connection.invoke(method, ...args); } catch (e) { setError(e instanceof Error ? e.message : 'Action failed'); } }
  const board = snapshot?.feud; const enabled = status === 'Connected';
  return <main className="game-screen"><div className="display-controls">{host ? <><button onClick={() => void enableAudio()}>{audioEnabled ? 'Audio enabled' : 'Enable audio'}</button><label>Sound <input type="range" min="0" max="1" step="0.05" value={volume} onChange={e => setVolume(Number(e.target.value))} /></label></> : <button onClick={() => void document.documentElement.requestFullscreen?.()}>Fullscreen</button>}</div>{!host && cue?.name === 'Strike' && <div key={cue.id} className="strike-overlay" aria-hidden="true">X</div>}<p className="eyebrow">Christmas Gameshow</p><h1>{snapshot?.activeFormatId === 'jeopardy' ? 'Jeopardy' : snapshot?.activeFormatId === 'trivia' ? 'Trivia Pursuit' : 'Family Feud'}</h1><p className="status" role="status">{status}</p>
  {host && recoveryRequired && <section className="host-controls" role="alert"><h2>Saved session does not match</h2><p>The saved session uses a different version or game content. Start a new session to play with the current content. The old session will be kept as a backup.</p><button disabled={!enabled} onClick={() => void command('StartNewSession')}>Start new session</button></section>}
  {!host && unavailable && <p>Waiting for the host to start a new session.</p>}
  {error && <p role="alert">{error}</p>}
  {snapshot && board ? <>
    {host && <section className="host-controls navigation"><h2>Show navigation</h2>
      <label>Quiz <select value={snapshot.activeFormatId} disabled={!enabled} onChange={e => void command('SelectFormat', e.target.value)}><option value="family-feud">Family Feud</option><option value="jeopardy">Jeopardy</option><option value="trivia">Trivia Pursuit</option></select></label>
      {snapshot.activeFormatId === 'family-feud' && <>
      <label>Round <select value={selectedRound} onChange={e => setSelectedRound(e.target.value)} disabled={!enabled}>{Array.from({ length: board.totalRounds }, (_, i) => <option value={i + 1} key={i}>Round {i + 1}</option>)}</select></label>
      <button disabled={!enabled || Number(selectedRound) === board.round} onClick={() => void command('SelectRound', Number(selectedRound))}>Go to round</button>
      </>}
      <button disabled={!enabled || snapshot.stage === 'OverallScoreboard'} onClick={() => void command('SetStage', 'OverallScoreboard')}>Show scoreboard</button>
      <button disabled={!enabled || snapshot.stage === 'ActiveGame'} onClick={() => void command('SetStage', 'ActiveGame')}>Show game board</button>
      {snapshot.activeFormatId === 'family-feud' && <p className="note">Going to another round starts that round fresh. Undo restores the previous round.</p>}</section>}
    {!host && snapshot.stage === 'OverallScoreboard' && <section className="scoreboard"><h2>Overall scoreboard</h2><div className="teams">{snapshot.teams.map(team => <section className="team" key={team.id} style={{ borderColor: team.color }}><h3>{team.name}</h3><strong>{team.score}</strong></section>)}</div></section>}
    {snapshot.activeFormatId === 'trivia' && (host || snapshot.stage !== 'OverallScoreboard') && <TriviaView board={snapshot.trivia} teams={snapshot.teams} host={host} privateAnswer={privateState?.trivia.answer ?? null} canUndo={privateState?.canUndo ?? false} enabled={enabled} rollCue={cue?.name === 'TriviaRoll' ? cue.id : null} command={command} />}
    {snapshot.activeFormatId === 'jeopardy' && (host || snapshot.stage !== 'OverallScoreboard') && <section className="jeopardy">
      {snapshot.jeopardy.current ? <div className="jeopardy-clue"><p className="eyebrow">{snapshot.jeopardy.current.category} - {snapshot.jeopardy.current.value} points</p><h2 className="question">{snapshot.jeopardy.current.text}</h2>{snapshot.jeopardy.current.answer && <p className="announcement">{snapshot.jeopardy.current.answer}</p>}</div> : <><p>{snapshot.jeopardy.complete ? 'All clues have been played.' : 'Choose a clue.'}</p><div className="jeopardy-grid">{snapshot.jeopardy.categories.map(category => <section key={category.name}><h3>{category.name}</h3>{category.clues.map(clue => host ? <button key={clue.id} disabled={!enabled || clue.used} onClick={() => void command('JeopardySelect', clue.id)}>{clue.used ? 'Played' : clue.value}</button> : <div className="jeopardy-tile" key={clue.id}>{clue.used ? '' : clue.value}</div>)}</section>)}</div></>}
      <div className="teams">{snapshot.teams.map(team => <section className="team" key={team.id} style={{ borderColor: team.color }}><h3>{team.name}</h3><strong>{team.score}</strong>{host && <div className="actions"><button disabled={!enabled} onClick={() => void command('AdjustScore', team.id, -1)}>-1</button><button disabled={!enabled} onClick={() => void command('AdjustScore', team.id, 1)}>+1</button></div>}</section>)}</div>
      {host && privateState && <section className="host-controls"><h2>Clue controls</h2>{snapshot.jeopardy.current && <><p><b>Answer:</b> {privateState.jeopardy.answer}</p>{snapshot.teams.map(team => <div key={team.id}><b>{team.name}:</b> <button disabled={!enabled || snapshot.jeopardy.current?.answer !== null || snapshot.jeopardy.attempted.includes(team.id)} onClick={() => void command('JeopardyCorrect', team.id)}>Correct (+{snapshot.jeopardy.current!.value})</button><button className="danger" disabled={!enabled || snapshot.jeopardy.current?.answer !== null || snapshot.jeopardy.attempted.includes(team.id)} onClick={() => void command('JeopardyIncorrect', team.id)}>Incorrect (-{snapshot.jeopardy.current!.value})</button></div>)}<button disabled={!enabled || snapshot.jeopardy.current.answer !== null} onClick={() => void command('JeopardyReveal')}>Reveal answer</button><button disabled={!enabled} onClick={() => void command('JeopardyClose')}>Close clue</button></>}<div><button disabled={!enabled || !privateState.canUndo} onClick={() => void command('Undo')}>Undo last action</button></div></section>}
    </section>}
    <div hidden={snapshot.activeFormatId !== 'family-feud' || (!host && snapshot.stage === 'OverallScoreboard')}><p className="stage">Round {board.round} / {board.totalRounds} - {label(board.phase)} - x{board.multiplier}</p>
    <h2 key={cue?.name === 'RevealQuestion' ? cue.id : 'question'} className={'question' + (!host && cue?.name === 'RevealQuestion' ? ' question-intro' : '')}>{board.question ?? 'Get ready for the next question'}</h2>
    <div key={!host && ['RevealAnswer', 'StealSuccess', 'AwardRound'].includes(cue?.name ?? '') ? cue?.id : 'pool'} className="round-pool"><span>ROUND POINTS</span><strong>{board.pool}</strong></div>
    <div className="answer-board">{board.answers.map(a => <div className={'answer-tile ' + (a.text && !host && cue?.ranks.includes(a.rank) && ['RevealAnswer', 'StealSuccess'].includes(cue.name) ? 'revealed' : '')} key={cue?.ranks.includes(a.rank) ? `${a.rank}-${cue.id}` : a.rank}><b>{a.rank}</b><span>{a.text ?? 'Hidden answer'}</span>{a.points !== null && <strong>{a.points}</strong>}</div>)}</div>
    <div className="strikes" aria-label={`${board.strikes} strikes`}>{Array.from({length: board.maxStrikes}, (_, i) => <span key={i} className={i < board.strikes ? 'hit' : ''}>X</span>)}</div>
    {board.phase === 'Steal' && <p className="announcement">STEAL OPPORTUNITY!</p>}
    {board.winner && <p className="announcement">{snapshot.teams.find(t => t.id === board.winner)?.name} wins the round{board.awarded ? '!' : ' - ready to award'}</p>}
    <div className="teams">{snapshot.teams.map(team => <section className={'team ' + (board.activeTeam === team.id ? 'active' : '')} key={team.id} style={{ borderColor: team.color }}><h3>{team.name}</h3><strong>{team.score}</strong>{host && <div className="actions"><button disabled={!enabled} onClick={() => void command('AdjustScore', team.id, -1)}>-1</button><button disabled={!enabled} onClick={() => void command('AdjustScore', team.id, 1)}>+1</button></div>}</section>)}</div>
    {host && privateState && <section className="host-controls"><h2>Round controls</h2><p><b>Question:</b> {privateState.feud.question}</p><p>Active team: {snapshot.teams.find(t => t.id === board.activeTeam)?.name ?? 'Not selected'} - Strikes: {board.strikes}/{board.maxStrikes}</p>
    {board.phase === 'Introduction' && <button disabled={!enabled} onClick={() => void command('RevealQuestion')}>Reveal question</button>}
    {board.phase === 'FaceOff' && <div><p>Select face-off winner:</p>{snapshot.teams.map(t => <button key={t.id} disabled={!enabled} onClick={() => void command('SelectTeam', t.id)}>{t.name}</button>)}</div>}
    <p>{board.phase === 'Steal' ? 'Select an answer for a successful steal:' : 'Answers:'}</p><div className="host-answers">{privateState.feud.answers.map(a => <button key={a.id} disabled={!enabled || a.revealed || !['Guessing', 'Steal'].includes(board.phase)} onClick={() => void command(board.phase === 'Steal' ? 'StealSuccess' : 'RevealAnswer', a.id)}>{a.text} - {a.points}{a.revealed ? ' (revealed)' : ''}</button>)}</div>
    {board.phase === 'Guessing' && <button className="danger" disabled={!enabled} onClick={() => void command('Strike')}>Incorrect answer X</button>}
    {['Guessing', 'Steal'].includes(board.phase) && <button disabled={!enabled || board.strikes === 0} onClick={() => void command('RemoveStrike')}>Remove strike</button>}
    {board.phase === 'Steal' && <button className="danger" disabled={!enabled} onClick={() => void command('StealFailure')}>Steal unsuccessful</button>}
    {board.phase === 'Result' && <><button disabled={!enabled} onClick={() => void command('RevealRemaining')}>Reveal remaining answers</button><button disabled={!enabled || board.awarded} onClick={() => void command('AwardRound')}>Award {board.pool * board.multiplier} points</button><button disabled={!enabled || !board.awarded || board.round >= board.totalRounds} onClick={() => void command('NextRound')}>Next round</button>{!board.awarded && <details><summary>Override winner</summary>{snapshot.teams.map(t => <button key={t.id} disabled={!enabled} onClick={() => void command('OverrideWinner', t.id)}>{t.name}</button>)}</details>}</>}
    <div><button disabled={!enabled || !privateState.canUndo} onClick={() => void command('Undo')}>Undo last action</button></div></section>}
  </div></> : !recoveryRequired && !unavailable && <p>Waiting for the current session...</p>}<a href="/">Back to screen selection</a></main>;
}
function App() { const path = window.location.pathname.replace(/\/$/, ''); if (path === '/host' || path === '/contestant') return <Screen host={path === '/host'} />; return <main><p className="eyebrow">A family Christmas production</p><h1>Christmas Gameshow</h1><p>Choose a screen to get started.</p><nav><a href="/host">Host screen</a><a href="/contestant">Contestant screen</a></nav></main>; }
createRoot(document.getElementById('root')!).render(<App />);
