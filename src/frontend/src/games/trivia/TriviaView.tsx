import { useEffect, useState } from 'react';

export type Trivia = { limit: number; leadBonus: number; catchupBonus: number; activeTeam: string; phase: string; color: string | null; answered: number; categories: { id: string; name: string; color: string }[]; teams: { teamId: string; colors: string[] }[]; question: string | null; answer: string | null; winner: string | null; tie: boolean; awarded: boolean; awardedPoints: number };
type Team = { id: string; name: string; color: string; score: number };
type Props = { board: Trivia; teams: Team[]; host: boolean; privateAnswer: string | null; canUndo: boolean; enabled: boolean; rollCue: number | null; command: (method: string, ...args: (string | number)[]) => Promise<void> };

function Pie({ board, team }: { board: Trivia; team: Team }) {
  const owned = board.teams.find(t => t.teamId === team.id)?.colors ?? [];
  return <section className={'trivia-team' + (board.activeTeam === team.id && board.phase !== 'Complete' ? ' active' : '')}>
    <h3>{team.name}</h3><svg viewBox="0 0 200 200" role="img" aria-label={`${team.name}: ${owned.length} of 6 pieces`}>
      {board.categories.map((category, i) => {
        const start = (i * 60 - 90) * Math.PI / 180, end = ((i + 1) * 60 - 90) * Math.PI / 180;
        return <path key={category.id} d={`M100 100 L${100 + 90 * Math.cos(start)} ${100 + 90 * Math.sin(start)} A90 90 0 0 1 ${100 + 90 * Math.cos(end)} ${100 + 90 * Math.sin(end)} Z`} fill={owned.includes(category.id) ? category.color : '#253252'} stroke="#e9d39a" strokeWidth="3" />;
      })}
    </svg><p>{owned.length} / 6 pieces</p><small>Overall score: {team.score}</small>
  </section>;
}
export default function TriviaView({ board, teams, host, privateAnswer, canUndo, enabled, rollCue, command }: Props) {
  const [limit, setLimit] = useState(board.limit);
  const [lead, setLead] = useState(board.leadBonus);
  const [catchup, setCatchup] = useState(board.catchupBonus);
  const [startingTeam, setStartingTeam] = useState(board.activeTeam);
  useEffect(() => { if (board.phase === 'Ready') { setLimit(board.limit); setLead(board.leadBonus); setCatchup(board.catchupBonus); setStartingTeam(board.activeTeam); } }, [board.limit, board.leadBonus, board.catchupBonus, board.activeTeam, board.phase]);
  const color = board.categories.find(c => c.id === board.color);
  const active = teams.find(t => t.id === board.activeTeam);
  const winner = teams.find(t => t.id === board.winner);
  const opponent = teams.find(t => t.id !== board.winner);
  const bonus = winner && opponent && winner.score < opponent.score ? board.catchupBonus : board.leadBonus;
  const unchanged = limit === board.limit && lead === board.leadBonus && catchup === board.catchupBonus && startingTeam === board.activeTeam;
  return <section className="trivia">
    <p className="stage">Questions answered: {board.answered} / {board.limit}</p>
    <div className="trivia-layout"><Pie board={board} team={teams[0]} /><div className="trivia-center">
      <div key={rollCue ?? 'die'} className={'trivia-die' + (rollCue ? ' rolling' : '')} style={{ background: color?.color ?? '#334467' }} aria-label={color ? `Rolled ${color.name}` : 'Die not rolled'}><span>{color ? color.name : 'Roll'}</span><b aria-hidden="true">&#9679;</b></div>
      {board.phase !== 'Complete' && <p className="announcement">{active?.name}'s turn</p>}
      {board.question && <h2 className="question">{board.question}</h2>}
      {board.answer && <p>Answer: <strong>{board.answer}</strong></p>}
      {board.phase === 'Complete' && <p className="announcement">{board.tie ? 'The round is tied!' : `${winner?.name} wins the round!`}</p>}
      {board.awarded && <p>{board.awardedPoints} bonus points awarded</p>}
    </div><Pie board={board} team={teams[1]} /></div>
    <div className="trivia-legend">{board.categories.map(c => <span key={c.id}><i style={{ background: c.color }} />{c.name}</span>)}</div>
    {host && <section className="host-controls"><h2>Trivia controls</h2>
      {board.phase === 'Ready' && board.answered === 0 && <div className="trivia-setup">
        <label>Question limit <input type="number" min="1" max="999" value={limit} onChange={e => setLimit(Number(e.target.value))} /></label>
        <label>Starting team <select value={startingTeam} onChange={e => setStartingTeam(e.target.value)}>{teams.map(t => <option value={t.id} key={t.id}>{t.name}</option>)}</select></label>
        <label>Bonus if ahead or tied <input type="number" min="0" max="100000" value={lead} onChange={e => setLead(Number(e.target.value))} /></label>
        <label>Bonus if behind <input type="number" min="0" max="100000" value={catchup} onChange={e => setCatchup(Number(e.target.value))} /></label>
        <button disabled={!enabled || unchanged || !Number.isInteger(limit) || !Number.isInteger(lead) || !Number.isInteger(catchup) || limit < 1 || limit > 999 || lead < 0 || catchup < lead || catchup > 100000} onClick={() => void command('TriviaConfigure', limit, lead, catchup, startingTeam)}>Apply setup</button>
      </div>}
      {['Ready', 'Result'].includes(board.phase) && <button disabled={!enabled || (board.phase === 'Ready' && !unchanged)} onClick={() => void command('TriviaRoll')}>Roll die</button>}
      {board.phase === 'Ready' && !unchanged && <p>Apply your setup before rolling.</p>}
      {board.phase === 'Question' && <><p><b>Answer:</b> {privateAnswer}</p><button disabled={!enabled} onClick={() => void command('TriviaCorrect')}>Correct</button><button className="danger" disabled={!enabled} onClick={() => void command('TriviaIncorrect')}>Incorrect</button></>}
      {board.phase === 'Complete' && board.winner && !board.awarded && <button disabled={!enabled} onClick={() => void command('TriviaAward')}>Award {bonus} bonus points</button>}
      {board.phase !== 'Ready' && <button disabled={!enabled} onClick={() => { if (window.confirm('Start a new trivia round? You can undo this action.')) void command('TriviaReset'); }}>Start new round</button>}
      <div><button disabled={!enabled || !canUndo} onClick={() => void command('Undo')}>Undo last action</button></div>
    </section>}
  </section>;
}
