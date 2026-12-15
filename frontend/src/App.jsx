import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { api, patch, post, put } from './lib/api'

const ROLE_LABEL = { Administrator: 'Administrator', Examiner: 'Examiner', Student: 'Student' }
const NAV = {
  Administrator: [ ['overview', 'Overview', '◫'], ['people', 'People', '♙'], ['subjects', 'Subjects', '▤'], ['questions', 'Question bank', '▦'], ['exams', 'Examinations', '▣'], ['results', 'Results', '▥'], ['activity', 'Integrity monitor', '◉'] ],
  Examiner: [ ['overview', 'Overview', '◫'], ['questions', 'Question bank', '▦'], ['exams', 'Examinations', '▣'], ['results', 'Results', '▥'], ['activity', 'Integrity monitor', '◉'] ],
  Student: [ ['exams', 'My examinations', '▣'], ['results', 'My results', '▥'] ],
}

function Glyph({ children, className = '' }) { return <span className={`glyph ${className}`} aria-hidden="true">{children}</span> }
function initials(name = '') { return name.split(' ').filter(Boolean).slice(0, 2).map(x => x[0]).join('').toUpperCase() }
function dateLabel(value, withTime = true) {
  if (!value) return '—'
  return new Intl.DateTimeFormat('en-IN', withTime ? { day: '2-digit', month: 'short', hour: '2-digit', minute: '2-digit' } : { day: '2-digit', month: 'short', year: 'numeric' }).format(new Date(value))
}
function formatTime(seconds) {
  const safe = Math.max(0, seconds)
  return `${String(Math.floor(safe / 3600)).padStart(2, '0')}:${String(Math.floor((safe % 3600) / 60)).padStart(2, '0')}:${String(safe % 60).padStart(2, '0')}`
}

export default function App() {
  const [session, setSession] = useState(() => {
    try { return JSON.parse(localStorage.getItem('examsphere.user') || 'null') } catch { return null }
  })
  const [page, setPage] = useState(session?.role === 'Student' ? 'exams' : 'overview')
  const [toast, setToast] = useState('')
  const [activeExam, setActiveExam] = useState(null)
  const [loadingSession, setLoadingSession] = useState(Boolean(localStorage.getItem('examsphere.token')))

  const notify = useCallback((message) => {
    setToast(message)
    window.clearTimeout(window.__examSphereToast)
    window.__examSphereToast = window.setTimeout(() => setToast(''), 3600)
  }, [])

  useEffect(() => {
    const token = localStorage.getItem('examsphere.token')
    if (!token) { setLoadingSession(false); return }
    api('/auth/me').then(me => {
      const next = { id: me.id, fullName: me.name, email: me.email, role: me.role }
      localStorage.setItem('examsphere.user', JSON.stringify(next))
      setSession(next)
    }).catch(() => { setSession(null) }).finally(() => setLoadingSession(false))
    const onUnauthorized = () => setSession(null)
    window.addEventListener('examsphere:unauthorized', onUnauthorized)
    return () => window.removeEventListener('examsphere:unauthorized', onUnauthorized)
  }, [])

  function handleLogin(payload) {
    localStorage.setItem('examsphere.token', payload.token)
    localStorage.setItem('examsphere.user', JSON.stringify(payload.user))
    setSession(payload.user)
    setPage(payload.user.role === 'Student' ? 'exams' : 'overview')
    notify(`Welcome back, ${payload.user.fullName.split(' ')[0]}.`)
  }

  function logout() {
    localStorage.removeItem('examsphere.token')
    localStorage.removeItem('examsphere.user')
    setSession(null)
    setActiveExam(null)
  }

  if (loadingSession) return <div className="boot-screen"><div className="brand-mark large">E</div><p>Restoring your workspace…</p></div>
  if (!session) return <LoginPage onLogin={handleLogin} />
  if (activeExam) return <ExamWorkspace exam={activeExam} onExit={() => { setActiveExam(null); setPage('exams') }} onComplete={() => { setActiveExam(null); setPage('results'); notify('Submission received. Your result will appear after the examiner publishes it.') }} notify={notify} />

  const navItems = NAV[session.role] || []
  const title = navItems.find(x => x[0] === page)?.[1] || 'Workspace'

  return (
    <div className="app-shell">
      <aside className="sidebar">
        <div className="brand-lockup"><div className="brand-mark">E</div><div><div className="brand-name">ExamSphere</div><div className="brand-subtitle">ASSESSMENT PLATFORM</div></div></div>
        <div className="workspace-label">WORKSPACE</div>
        <nav className="side-nav">
          {navItems.map(([id, label, icon]) => <button key={id} className={`nav-item ${page === id ? 'active' : ''}`} onClick={() => { setPage(id) }}><Glyph>{icon}</Glyph><span>{label}</span>{id === 'activity' && <i className="nav-dot" />}</button>)}
        </nav>
        <div className="sidebar-bottom">
          <div className="security-card"><div className="security-icon">✦</div><div><strong>Exam integrity</strong><p>Sessions are monitored using browser activity signals.</p></div></div>
          <div className="profile-row"><div className="avatar">{initials(session.fullName)}</div><div className="profile-meta"><strong>{session.fullName}</strong><span>{ROLE_LABEL[session.role]}</span></div><button className="icon-button logout-button" title="Sign out" onClick={logout}>↗</button></div>
        </div>
      </aside>
      <main className="main-area">
        <header className="topbar"><div><div className="eyebrow">EXAMSPHERE / {session.role.toUpperCase()}</div><h1>{title}</h1></div><div className="topbar-actions"><div className="system-status"><span className="status-pulse" /> System operational</div><div className="top-avatar">{initials(session.fullName)}</div></div></header>
        <div className="page-content">
          {page === 'overview' && <OverviewPage role={session.role} notify={notify} />}
          {page === 'people' && session.role === 'Administrator' && <PeoplePage notify={notify} />}
          {page === 'subjects' && session.role === 'Administrator' && <SubjectsPage notify={notify} />}
          {page === 'questions' && session.role !== 'Student' && <QuestionsPage notify={notify} />}
          {page === 'exams' && session.role === 'Student' && <StudentExamsPage onStart={setActiveExam} notify={notify} />}
          {page === 'exams' && session.role !== 'Student' && <ExamsPage session={session} notify={notify} />}
          {page === 'results' && <ResultsPage role={session.role} />}
          {page === 'activity' && session.role !== 'Student' && <ActivityPage />}
        </div>
        <footer className="app-footer"><span>ExamSphere <b>·</b> Secure assessment workspace</span><span>All examination timestamps are enforced by the server in UTC.</span></footer>
      </main>
      {toast && <div className="toast"><span>✓</span>{toast}</div>}
    </div>
  )
}

function LoginPage({ onLogin }) {
  const [email, setEmail] = useState('admin@examsphere.local')
  const [password, setPassword] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  async function submit(event) {
    event.preventDefault(); setBusy(true); setError('')
    try { onLogin(await post('/auth/login', { email, password })) }
    catch (err) { setError(err.message || 'Unable to sign in.') }
    finally { setBusy(false) }
  }
  return (
    <div className="login-screen">
      <div className="login-visual"><div className="visual-grid" /><div className="visual-content"><div className="brand-lockup light"><div className="brand-mark">E</div><div><div className="brand-name">ExamSphere</div><div className="brand-subtitle">ASSESSMENT PLATFORM</div></div></div><div className="visual-copy"><div className="pill pill-light"><span className="status-pulse" /> BUILT FOR TRUSTED ASSESSMENT</div><h1>Examinations,<br /><em>with clarity.</em></h1><p>A focused workspace for institutions to create assessments, support students and review examination integrity.</p></div><div className="visual-foot"><span>01 / ASSESS</span><span>02 / EVALUATE</span><span>03 / IMPROVE</span></div></div>
      </div>
      <div className="login-panel"><div className="login-form-wrap"><div className="mobile-brand"><div className="brand-mark">E</div><strong>ExamSphere</strong></div><div className="eyebrow">YOUR ACADEMIC WORKSPACE</div><h2>Welcome back</h2><p className="muted">Sign in to continue to your examination workspace.</p>
        <form onSubmit={submit} className="form-stack"><label>Email address<input type="email" value={email} onChange={e => setEmail(e.target.value)} placeholder="name@institution.edu" required /></label><label>Password<input type="password" value={password} onChange={e => setPassword(e.target.value)} placeholder="Enter your password" required /></label>{error && <div className="inline-error">{error}</div>}<button className="button button-primary button-wide" disabled={busy}>{busy ? 'Signing in…' : 'Sign in'} <span>→</span></button></form>
        <div className="demo-access"><div className="demo-title"><span>DEMO ACCESS</span><span className="demo-tag">Development only</span></div><p><b>Administrator</b> admin@examsphere.local</p><p><b>Examiner</b> examiner@examsphere.local</p><p><b>Student</b> student@examsphere.local</p><small>Use the unique Development password configured during local setup. Demo accounts are for local development only.</small></div>
        <div className="login-legal">Protected access · ExamSphere</div>
      </div></div>
    </div>
  )
}

function OverviewPage({ role, notify }) {
  const [stats, setStats] = useState(null)
  const [error, setError] = useState('')
  useEffect(() => {
    api('/dashboard/overview')
      .then(setStats)
      .catch(err => setError(err.message))
  }, [])

  if (error) return <ErrorPanel message={error} />
  if (!stats) return <Loading />

  const metrics = [
    ['Students', stats.totalStudents, '♙', 'Registered / assigned learners'],
    ['Examiners', stats.totalExaminers, '♧', 'Active examiner accounts'],
    ['Examinations', stats.totalExams, '▣', 'Across your workspace'],
    ['Upcoming', stats.upcomingExams, '◷', 'Scheduled to start'],
    ['Active now', stats.activeExams, '◉', 'Within scheduled window'],
    ['Completed', stats.completedExams, '✓', 'Past scheduled end'],
  ]

  return <>
    <div className="welcome-row">
      <div>
        <div className="eyebrow">LIVE OVERVIEW</div>
        <h2>{role === 'Administrator' ? 'Your institution at a glance' : 'Your examination activity'}</h2>
        <p>Monitor participation, outcomes and examination integrity.</p>
      </div>
      <div className="date-chip">◷ &nbsp; {new Intl.DateTimeFormat('en-IN', { weekday: 'long', day: '2-digit', month: 'long' }).format(new Date())}</div>
    </div>

    <div className="stats-grid dashboard-stats">
      {metrics.map(([label, value, icon, caption], index) => (
        <div className={`stat-card stat-${index % 4}`} key={label}>
          <div className="stat-top"><span>{label}</span><span className="stat-icon">{icon}</span></div>
          <div className="stat-value">{value ?? 0}</div>
          <div className="stat-caption">{caption}</div>
        </div>
      ))}
    </div>

    <div className="overview-grid dashboard-block">
      <div className="panel">
        <div className="panel-heading">
          <div><div className="eyebrow">PERFORMANCE</div><h3>Assessment snapshot</h3></div>
          <span className="soft-badge">All time</span>
        </div>
        <div className="snapshot-number">{stats.totalAttempts ?? 0}<span> attempts recorded</span></div>
        <div className="snapshot-track"><div style={{ width: `${stats.totalAttempts ? Math.min(100, stats.totalResults / stats.totalAttempts * 100) : 0}%` }} /></div>
        <div className="snapshot-foot">
          <span>{stats.totalResults ?? 0} evaluated results</span>
          <span>{stats.totalAttempts ? Math.round(stats.totalResults / stats.totalAttempts * 100) : 0}% evaluated</span>
        </div>
        <div className="mini-stats dashboard-outcomes">
          <div><strong>{stats.passedResults ?? 0}</strong><span>Passed</span></div>
          <div><strong>{stats.failedResults ?? 0}</strong><span>Not passed</span></div>
          <div><strong>{Number(stats.averageScore || 0).toFixed(1)}%</strong><span>Average score</span></div>
        </div>
      </div>
      <div className="panel insight-panel">
        <div className="insight-orbit">✦</div>
        <div className="eyebrow">EXAM INTEGRITY</div>
        <h3>Clarity for every attempt.</h3>
        <p>Browser activity is recorded as review signals. Inspect the student-wise activity timeline; events are not automatic proof of misconduct.</p>
        <button className="text-button" onClick={() => notify('Open the Integrity monitor from the left navigation.')}>How monitoring works <span>↗</span></button>
      </div>
    </div>

    <section className="panel dashboard-block">
      <div className="panel-heading"><div><div className="eyebrow">EXAM INTEGRITY</div><h3>Recorded activity signals</h3><p>Counts for examinations in your management scope.</p></div><span className="soft-badge">{stats.flaggedEvents ?? 0} total signals</span></div>
      <div className="activity-summary dashboard-activity-summary">
        {[
          ['Tab switches', stats.tabSwitchEvents],
          ['Window focus losses', stats.windowBlurEvents],
          ['Fullscreen exits', stats.fullscreenExitEvents],
          ['Copy / paste / context menu', stats.copyPasteEvents],
        ].map(([label, value]) => <div className="activity-metric" key={label}><span>{label}</span><strong>{value ?? 0}</strong></div>)}
      </div>
    </section>

    <section className="panel table-panel dashboard-block">
      <div className="panel-heading"><div><div className="eyebrow">PARTICIPATION</div><h3>Examination-wise participation</h3><p>Assigned students compared with students who have started an attempt.</p></div></div>
      <div className="table-wrap"><table><thead><tr><th>Examination</th><th>Assigned students</th><th>Attempted students</th><th>Completed attempts</th></tr></thead><tbody>
        {(stats.participationByExam || []).map(exam => <tr key={exam.examId}><td><strong>{exam.examTitle}</strong></td><td>{exam.assignedStudents}</td><td>{exam.attemptedStudents}</td><td>{exam.completedAttempts}</td></tr>)}
      </tbody></table>{!(stats.participationByExam || []).length && <EmptyState title="No examinations yet" text="Create an examination to see student participation here." />}</div>
    </section>

    <section className="panel dashboard-block">
      <div className="panel-heading"><div><div className="eyebrow">RECENT ACTIVITY</div><h3>Student activity log</h3><p>Recent events across examinations you can access.</p></div><button className="text-button" onClick={() => notify('Use the Integrity monitor page to inspect the full activity log.')}>View full log ↗</button></div>
      <div className="timeline-list">
        {(stats.recentActivity || []).map(event => <div className="timeline-row" key={event.id}>
          <div className="timeline-marker">◉</div>
          <div className="timeline-main"><strong>{event.studentName}</strong><span>{event.eventType.replaceAll('-', ' ')} · {event.examTitle}</span><small>{event.details || 'No additional details'}</small></div>
          <time>{dateLabel(event.occurredAtUtc)}</time>
        </div>)}
        {!(stats.recentActivity || []).length && <EmptyState title="No activity signals" text="Student browser activity will appear here during examination attempts." />}
      </div>
    </section>
  </>
}

function PeoplePage({ notify }) {
  const emptyForm = { fullName: '', email: '', password: '', role: 'Student' }
  const [users, setUsers] = useState([])
  const [form, setForm] = useState(emptyForm)
  const [editingUser, setEditingUser] = useState(null)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')

  const load = useCallback(() =>
    api('/admin/users').then(setUsers).catch(err => setError(err.message)), [])

  useEffect(() => { load() }, [load])

  function resetForm() {
    setEditingUser(null)
    setForm(emptyForm)
    setError('')
  }

  function startEditing(user) {
    setEditingUser(user)
    setForm({ fullName: user.fullName, email: user.email, password: '', role: user.role })
    setError('')
    window.scrollTo({ top: 0, behavior: 'smooth' })
  }

  async function saveUser(event) {
    event.preventDefault()
    setBusy(true)
    setError('')
    try {
      if (editingUser) {
        await put(`/admin/users/${editingUser.id}`, {
          fullName: form.fullName,
          email: form.email,
          role: form.role,
        })
        notify('Account details updated successfully.')
      } else {
        await post('/admin/users', form)
        notify('Account created successfully.')
      }
      resetForm()
      await load()
    } catch (err) {
      setError(err.message)
    } finally {
      setBusy(false)
    }
  }

  async function toggle(user) {
    setError('')
    try {
      await patch(`/admin/users/${user.id}/status`, { isActive: !user.isActive })
      await load()
      notify(`${user.fullName} ${user.isActive ? 'deactivated' : 'activated'}.`)
    } catch (err) {
      setError(err.message)
    }
  }

  return <>
    <PageIntro eyebrow="INSTITUTION" title="People & access" description="Create accounts, update user details and control access for examiners and students." />
    <div className="content-grid">
      <section className="panel">
        <div className="panel-heading">
          <div>
            <h3>{editingUser ? 'Edit account' : 'Create an account'}</h3>
            <p>{editingUser ? 'Update the selected account details.' : 'New accounts can sign in immediately.'}</p>
          </div>
          {editingUser && <span className="soft-badge">Editing</span>}
        </div>
        <form className="form-grid" onSubmit={saveUser}>
          <label>Full name<input value={form.fullName} onChange={e => setForm({ ...form, fullName: e.target.value })} required minLength="2" maxLength="120" /></label>
          <label>Email address<input type="email" value={form.email} onChange={e => setForm({ ...form, email: e.target.value })} required maxLength="255" /></label>
          {!editingUser && <label>Temporary password<input type="password" value={form.password} onChange={e => setForm({ ...form, password: e.target.value })} required minLength="12" maxLength="128" autoComplete="new-password" /></label>}
          <label>Role<select value={form.role} onChange={e => setForm({ ...form, role: e.target.value })}><option>Student</option><option>Examiner</option><option>Administrator</option></select></label>
          {editingUser && <p className="muted full-span">Password is not changed when editing an account. Existing examination records remain associated with this user.</p>}
          {error && <div className="inline-error full-span">{error}</div>}
          <div className="form-actions full-span" style={{ gap: 9 }}>
            {editingUser && <button type="button" className="button button-secondary" onClick={resetForm} disabled={busy}>Cancel editing</button>}
            <button className="button button-primary" disabled={busy}>{busy ? (editingUser ? 'Saving…' : 'Creating…') : (editingUser ? 'Save changes' : 'Create account')} <span>{editingUser ? '→' : '＋'}</span></button>
          </div>
        </form>
      </section>
      <section className="panel table-panel">
        <div className="panel-heading">
          <div><h3>Directory</h3><p>{users.length} accounts in the institution</p></div>
          <span className="soft-badge">{users.filter(x => x.isActive).length} active</span>
        </div>
        <div className="table-wrap">
          <table>
            <thead><tr><th>Person</th><th>Role</th><th>Status</th><th>Actions</th></tr></thead>
            <tbody>{users.map(user => <tr key={user.id}>
              <td><div className="person-cell"><div className="avatar small">{initials(user.fullName)}</div><div><strong>{user.fullName}</strong><small>{user.email}</small></div></div></td>
              <td><span className="role-tag">{user.role}</span></td>
              <td><StatusPill active={user.isActive} /></td>
              <td>
                <button className="table-action" onClick={() => startEditing(user)}>Edit</button>
                <button className="table-action" onClick={() => toggle(user)}>{user.isActive ? 'Deactivate' : 'Activate'}</button>
              </td>
            </tr>)}</tbody>
          </table>
          {!users.length && <EmptyState title="No accounts found" text="Create an account to add someone to the institution." />}
        </div>
      </section>
    </div>
  </>
}

function SubjectsPage({ notify }) {
  const [subjects, setSubjects] = useState([]); const [form, setForm] = useState({ name: '', code: '', description: '' }); const [error, setError] = useState('')
  const load = useCallback(() => api('/subjects').then(setSubjects).catch(err => setError(err.message)), [])
  useEffect(() => { load() }, [load])
  async function create(event) { event.preventDefault(); setError(''); try { await post('/subjects', form); setForm({ name: '', code: '', description: '' }); await load(); notify('Subject added to the catalogue.') } catch (err) { setError(err.message) } }
  async function deactivate(subject) { try { await patch(`/subjects/${subject.id}/deactivate`, {}); await load(); notify('Subject deactivated.') } catch (err) { setError(err.message) } }
  return <><PageIntro eyebrow="ACADEMIC CATALOGUE" title="Subjects" description="Organise question banks and examinations by subject." /><div className="content-grid compact-grid"><section className="panel"><div className="panel-heading"><div><h3>Add a subject</h3><p>Use a short, unique subject code.</p></div></div><form className="form-stack" onSubmit={create}><label>Subject name<input value={form.name} onChange={e => setForm({ ...form, name: e.target.value })} placeholder="e.g. Data Structures" required /></label><label>Subject code<input value={form.code} onChange={e => setForm({ ...form, code: e.target.value.toUpperCase() })} placeholder="e.g. CS201" required /></label><label>Description<textarea value={form.description} onChange={e => setForm({ ...form, description: e.target.value })} rows="3" placeholder="Short description" /></label>{error && <div className="inline-error">{error}</div>}<button className="button button-primary">Add subject <span>＋</span></button></form></section><section className="panel"><div className="panel-heading"><div><h3>Subject catalogue</h3><p>{subjects.length} subjects available</p></div></div><div className="subject-list">{subjects.map((subject, i) => <div className="subject-row" key={subject.id}><div className={`subject-symbol symbol-${i % 4}`}>{subject.code.slice(0, 2)}</div><div className="subject-main"><strong>{subject.name}</strong><span>{subject.code} · {subject.description || 'No description'}</span></div><button className="table-action" onClick={() => deactivate(subject)}>Deactivate</button></div>)}</div></section></div></>
}

function QuestionsPage({ notify }) {
  const emptyForm = { subjectId: '', text: '', difficulty: 'Medium', marks: 1, options: ['', '', '', ''], correct: 0 }
  const [subjects, setSubjects] = useState([])
  const [questions, setQuestions] = useState([])
  const [form, setForm] = useState(emptyForm)
  const [editingQuestion, setEditingQuestion] = useState(null)
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)

  const load = useCallback(async () => {
    const [subjectRows, questionRows] = await Promise.all([api('/subjects'), api('/questions')])
    setSubjects(subjectRows)
    setQuestions(questionRows)
    if (!form.subjectId && subjectRows.length) {
      setForm(prev => ({ ...prev, subjectId: subjectRows[0].id }))
    }
  }, [form.subjectId])

  useEffect(() => { load().catch(err => setError(err.message)) }, [load])

  function resetForm() {
    setEditingQuestion(null)
    setForm({ ...emptyForm, subjectId: subjects[0]?.id || '' })
    setError('')
  }

  function startEditing(question) {
    const options = [...question.options].sort((a, b) => String(a.id).localeCompare(String(b.id)))
    const correctIndex = options.findIndex(option => option.isCorrect === true)
    setEditingQuestion(question)
    setForm({
      subjectId: question.subjectId,
      text: question.text,
      difficulty: question.difficulty,
      marks: question.marks,
      options: options.map(option => option.text),
      correct: correctIndex >= 0 ? correctIndex : 0,
    })
    setError('')
    window.scrollTo({ top: 0, behavior: 'smooth' })
  }

  function updateOption(index, value) {
    setForm(prev => ({ ...prev, options: prev.options.map((item, i) => i === index ? value : item) }))
  }

  async function deleteQuestion(question) {
    if (!window.confirm('Delete this question? Questions already used in an examination are protected.')) return
    setError('')
    try {
      await api(`/questions/${question.id}`, { method: 'DELETE' })
      if (editingQuestion?.id === question.id) resetForm()
      await load()
      notify('Question deleted.')
    } catch (err) {
      setError(err.message)
    }
  }

  async function saveQuestion(event) {
    event.preventDefault()
    setBusy(true)
    setError('')
    const payload = {
      subjectId: form.subjectId,
      text: form.text,
      difficulty: form.difficulty,
      marks: Number(form.marks),
      options: form.options.map((text, index) => ({ text, isCorrect: index === Number(form.correct) })),
    }
    try {
      if (editingQuestion) {
        await put(`/questions/${editingQuestion.id}`, payload)
        notify('Question updated successfully.')
      } else {
        await post('/questions', payload)
        notify('Question saved to the question bank.')
      }
      resetForm()
      await load()
    } catch (err) {
      setError(err.message)
    } finally {
      setBusy(false)
    }
  }

  return <>
    <PageIntro eyebrow="QUESTION BANK" title="Build better assessments" description="Create and maintain four-option MCQs with server-side answer keys and difficulty levels." />
    <div className="content-grid question-layout">
      <section className="panel">
        <div className="panel-heading">
          <div><h3>{editingQuestion ? 'Edit multiple-choice question' : 'New multiple-choice question'}</h3><p>Only the correct option is used by the evaluation engine.</p></div>
          <span className="soft-badge">MCQ · 4 options</span>
        </div>
        {editingQuestion && <div className="inline-error" style={{ marginBottom: 14 }}>If this question is already attached to an examination, the server will block changes to protect that assessment.</div>}
        <form onSubmit={saveQuestion} className="form-stack">
          <label>Subject<select value={form.subjectId} onChange={e => setForm({ ...form, subjectId: e.target.value })} required><option value="">Choose a subject</option>{subjects.map(subject => <option key={subject.id} value={subject.id}>{subject.name} ({subject.code})</option>)}</select></label>
          <label>Question prompt<textarea rows="4" value={form.text} onChange={e => setForm({ ...form, text: e.target.value })} placeholder="Write a clear question…" required minLength="10" maxLength="2000" /></label>
          <div className="option-label">ANSWER OPTIONS <span>Select the correct answer</span></div>
          <div className="options-editor">{form.options.map((option, index) => <div className={`option-input ${Number(form.correct) === index ? 'correct-option' : ''}`} key={index}>
            <button type="button" className="radio-choice" aria-label={`Mark option ${String.fromCharCode(65 + index)} as correct`} onClick={() => setForm({ ...form, correct: index })}>{Number(form.correct) === index ? '✓' : String.fromCharCode(65 + index)}</button>
            <input value={option} onChange={e => updateOption(index, e.target.value)} placeholder={`Option ${String.fromCharCode(65 + index)}`} required maxLength="500" />
          </div>)}</div>
          <div className="form-grid two">
            <label>Difficulty<select value={form.difficulty} onChange={e => setForm({ ...form, difficulty: e.target.value })}><option>Easy</option><option>Medium</option><option>Hard</option></select></label>
            <label>Marks<input type="number" min="0.5" max="100" step="0.5" value={form.marks} onChange={e => setForm({ ...form, marks: e.target.value })} required /></label>
          </div>
          {error && <div className="inline-error">{error}</div>}
          <div className="form-actions" style={{ gap: 9 }}>
            {editingQuestion && <button type="button" className="button button-secondary" onClick={resetForm} disabled={busy}>Cancel editing</button>}
            <button className="button button-primary" disabled={busy || !subjects.length}>{busy ? 'Saving question…' : (editingQuestion ? 'Save changes' : 'Save question')} <span>{editingQuestion ? '→' : '＋'}</span></button>
          </div>
        </form>
      </section>
      <section className="panel table-panel">
        <div className="panel-heading"><div><h3>Question bank</h3><p>{questions.length} questions · all subjects</p></div></div>
        <div className="question-list">
          {questions.map((question, index) => <article className="question-row" key={question.id}>
            <div className="question-index">{String(index + 1).padStart(2, '0')}</div>
            <div className="question-body">
              <div className="question-meta">
                <span>{question.subjectName}</span>
                <span className={`difficulty ${question.difficulty.toLowerCase()}`}>{question.difficulty}</span>
                <span>{question.marks} marks</span>
                <button className="table-action" onClick={() => startEditing(question)}>Edit</button>
                <button className="table-action" onClick={() => deleteQuestion(question)}>Delete</button>
              </div>
              <strong>{question.text}</strong>
              <div className="question-options">{question.options.map((option, optionIndex) => <span className={option.isCorrect ? 'answer-correct' : ''} key={option.id}>{String.fromCharCode(65 + optionIndex)}. {option.text}</span>)}</div>
            </div>
          </article>)}
          {!questions.length && <EmptyState title="No questions yet" text="Create your first multiple-choice question to populate the bank." />}
        </div>
      </section>
    </div>
  </>
}

function ExamsPage({ session, notify }) {
  const [exams, setExams] = useState([]);
  const [subjects, setSubjects] = useState([]);
  const [questions, setQuestions] = useState([]);
  const [students, setStudents] = useState([]);
  const [showForm, setShowForm] = useState(false);
  const [editingExam, setEditingExam] = useState(null);
  const [openMenuId, setOpenMenuId] = useState(null);
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);

  const localStart = new Date(Date.now() + 5 * 60000);
  const localEnd = new Date(Date.now() + 2 * 3600000);

  const toLocal = d =>
    new Date(d.getTime() - d.getTimezoneOffset() * 60000)
      .toISOString()
      .slice(0, 16);

  const emptyForm = {
    title: '',
    description: '',
    subjectId: '',
    startsAt: toLocal(localStart),
    endsAt: toLocal(localEnd),
    durationMinutes: '45',
    passingMarks: '15',
    questionIds: [],
    studentIds: [],
    isPublished: true
  };

  const [form, setForm] = useState(emptyForm);

  const load = useCallback(async () => {
    const [e, s, q, st] = await Promise.all([
      api('/exams'),
      api('/subjects'),
      api('/questions'),
      api('/users/students')
    ]);

    setExams(e);
    setSubjects(s);
    setQuestions(q);
    setStudents(st);

    setForm(prev => ({
      ...prev,
      subjectId: prev.subjectId || (s.length ? s[0].id : '')
    }));
  }, []);

  useEffect(() => {
    load().catch(err => setError(err.message));
  }, [load]);

  const eligibleQuestions = questions.filter(
    q => q.subjectId === form.subjectId
  );

  const totalMarks = eligibleQuestions
    .filter(q => form.questionIds.includes(q.id))
    .reduce((sum, q) => sum + Number(q.marks), 0);

  function toggleList(key, id) {
    setForm(prev => ({
      ...prev,
      [key]: prev[key].includes(id)
        ? prev[key].filter(x => x !== id)
        : [...prev[key], id]
    }));
  }

  async function togglePublish(exam) {
    try {
      await patch(`/exams/${exam.id}/publish`, {
        isPublished: !exam.isPublished
      });
      await load();
      notify(
        exam.isPublished
          ? 'Examination unpublished.'
          : 'Examination published.'
      );
    } catch (err) {
      setError(err.message);
    }
  }

  function handleEdit(exam) {
    const subject = subjects.find(s => s.id === exam.subjectId);

    if (!subject) {
      setError('Could not identify the subject for this examination.');
      return;
    }

    const asLocalDateTime = value => {
      const date = new Date(value);
      return new Date(date.getTime() - date.getTimezoneOffset() * 60000)
        .toISOString()
        .slice(0, 16);
    };

    setEditingExam(exam);
    setForm({
      title: exam.title || '',
      description: exam.description || '',
      subjectId: subject.id,
      startsAt: asLocalDateTime(exam.startsAtUtc),
      endsAt: asLocalDateTime(exam.endsAtUtc),
      durationMinutes: String(exam.durationMinutes ?? 45),
      passingMarks: String(exam.passingMarks ?? 0),
      questionIds: exam.questionIds || [],
      studentIds: exam.studentIds || [],
      isPublished: Boolean(exam.isPublished)
    });
    setError('');
    setOpenMenuId(null);
    setShowForm(true);
    window.scrollTo({ top: 0, behavior: 'smooth' });
  }

  function resetForm() {
    setEditingExam(null);
    setForm({
      ...emptyForm,
      subjectId: subjects.length ? subjects[0].id : ''
    });
    setShowForm(false);
    setError('');
  }

  async function saveExam(event) {
    event.preventDefault();
    setBusy(true);
    setError('');

    const payload = {
      title: form.title,
      description: form.description,
      subjectId: form.subjectId,
      questionIds: form.questionIds,
      studentIds: form.studentIds,
      startsAtUtc: new Date(form.startsAt).toISOString(),
      endsAtUtc: new Date(form.endsAt).toISOString(),
      durationMinutes: form.durationMinutes
        ? Number(form.durationMinutes)
        : null,
      passingMarks: Number(form.passingMarks),
      isPublished: form.isPublished
    };

    try {
      if (editingExam) {
        await put(`/exams/${editingExam.id}`, payload);
        notify('Examination updated successfully.');
      } else {
        await post('/exams', payload);
        notify('Examination created and assigned.');
      }

      resetForm();
      await load();
    } catch (err) {
      setError(err.message);
    } finally {
      setBusy(false);
    }
  }

  async function handleDelete(exam) {
    setOpenMenuId(null);

    const confirmed = window.confirm(
      `Delete "${exam.title}"?\n\nOnly unpublished examinations without student attempts can be deleted. This action cannot be undone.`
    );

    if (!confirmed) return;

    setBusy(true);
    setError('');

    try {
      await api(`/exams/${exam.id}`, { method: 'DELETE' });
      await load();
      notify('Examination deleted successfully.');
    } catch (err) {
      setError(err.message || 'Unable to delete this examination.');
    } finally {
      setBusy(false);
    }
  }

  return (
    <>
      <PageIntro
        eyebrow="ASSESSMENT MANAGEMENT"
        title="Examinations"
        description="Schedule assessments, select questions and assign eligible students."
        action={
          <button
            className="button button-primary"
            onClick={() => {
              if (showForm) {
                resetForm();
              } else {
                setEditingExam(null);
                setError('');
                setShowForm(true);
              }
            }}
          >
            {showForm ? 'Close form' : 'Create examination'}
            <span>{showForm ? '×' : '＋'}</span>
          </button>
        }
      />

      {showForm && (
        <section className="panel exam-form-panel">
          <div className="panel-heading">
            <div>
              <h3>
                {editingExam ? 'Edit examination' : 'Configure an examination'}
              </h3>
              <p>
                Server time controls when an attempt can start and when it
                must finish.
              </p>
            </div>
            <span className="soft-badge">
              {editingExam ? 'Editing assessment' : 'New assessment'}
            </span>
          </div>

          <form onSubmit={saveExam} className="form-stack">
            <div className="form-grid two">
              <label>
                Examination title
                <input
                  value={form.title}
                  onChange={e =>
                    setForm({ ...form, title: e.target.value })
                  }
                  required
                  maxLength="160"
                  placeholder="e.g. Data Structures Mid-Semester"
                />
              </label>

              <label>
                Subject
                <select
                  value={form.subjectId}
                  onChange={e =>
                    setForm({
                      ...form,
                      subjectId: e.target.value,
                      questionIds: []
                    })
                  }
                  required
                >
                  {subjects.map(s => (
                    <option key={s.id} value={s.id}>
                      {s.name}
                    </option>
                  ))}
                </select>
              </label>
            </div>

            <label>
              Description
              <textarea
                rows="2"
                value={form.description}
                onChange={e =>
                  setForm({ ...form, description: e.target.value })
                }
                placeholder="Instructions or context for students"
              />
            </label>

            <div className="form-grid three">
              <label>
                Scheduled start
                <input
                  type="datetime-local"
                  value={form.startsAt}
                  onChange={e =>
                    setForm({ ...form, startsAt: e.target.value })
                  }
                  required
                />
              </label>

              <label>
                Scheduled end
                <input
                  type="datetime-local"
                  value={form.endsAt}
                  onChange={e =>
                    setForm({ ...form, endsAt: e.target.value })
                  }
                  required
                />
              </label>

              <label>
                Duration (minutes)
                <input
                  type="number"
                  min="1"
                  max="300"
                  value={form.durationMinutes}
                  onChange={e =>
                    setForm({
                      ...form,
                      durationMinutes: e.target.value
                    })
                  }
                />
              </label>
            </div>

            <div className="section-divider">
              <span>QUESTION SELECTION</span>
              <b>
                {form.questionIds.length} selected · {totalMarks} total marks
              </b>
            </div>

            <div className="selection-grid">
              {eligibleQuestions.map(q => (
                <label className="selection-item" key={q.id}>
                  <input
                    type="checkbox"
                    checked={form.questionIds.includes(q.id)}
                    onChange={() => toggleList('questionIds', q.id)}
                  />
                  <span>
                    <strong>{q.text}</strong>
                    <small>{q.difficulty} · {q.marks} marks</small>
                  </span>
                </label>
              ))}

              {eligibleQuestions.length === 0 && (
                <p className="muted">
                  No questions in this subject yet. Add questions first.
                </p>
              )}
            </div>

            <div className="form-grid two">
              <label>
                Passing marks
                <input
                  type="number"
                  min="0"
                  max={Math.max(totalMarks, 0)}
                  step="0.5"
                  value={form.passingMarks}
                  onChange={e =>
                    setForm({
                      ...form,
                      passingMarks: e.target.value
                    })
                  }
                  required
                />
              </label>

              <label>
                Publication
                <select
                  value={String(form.isPublished)}
                  onChange={e =>
                    setForm({
                      ...form,
                      isPublished: e.target.value === 'true'
                    })
                  }
                >
                  <option value="true">Published</option>
                  <option value="false">Draft</option>
                </select>
              </label>
            </div>

            <div className="section-divider">
              <span>STUDENT ASSIGNMENTS</span>
              <b>{form.studentIds.length} selected</b>
            </div>

            <div className="selection-grid student-select-grid">
              {students.map(s => (
                <label className="selection-item" key={s.id}>
                  <input
                    type="checkbox"
                    checked={form.studentIds.includes(s.id)}
                    onChange={() => toggleList('studentIds', s.id)}
                  />
                  <span>
                    <strong>{s.fullName}</strong>
                    <small>{s.email}</small>
                  </span>
                </label>
              ))}

              {students.length === 0 && (
                <p className="muted">
                  Create student accounts before assigning this examination.
                </p>
              )}
            </div>

            {error && <div className="inline-error">{error}</div>}

            <div className="form-actions">
              <button
                className="button button-primary"
                disabled={busy || !form.questionIds.length}
              >
                {busy
                  ? 'Saving…'
                  : editingExam
                    ? 'Save changes'
                    : 'Create examination'}
                <span>→</span>
              </button>

              {editingExam && (
                <button
                  type="button"
                  className="button button-secondary"
                  onClick={resetForm}
                  disabled={busy}
                >
                  Cancel editing
                </button>
              )}
            </div>
          </form>
        </section>
      )}

      {error && !showForm && (
        <div className="inline-error">{error}</div>
      )}

      <div className="exam-grid">
        {exams.map(exam => (
          <article className="exam-card" key={exam.id}>
            <div className="exam-card-top">
              <span
                className={`exam-status ${String(exam.status || '')
                  .toLowerCase()
                  .replaceAll(' ', '-')}`}
              >
                {exam.status || (exam.isPublished ? 'Published' : 'Draft')}
              </span>

              <div className="exam-menu-wrapper">
                <button
                  type="button"
                  className="exam-more"
                  aria-label="Examination actions"
                  aria-expanded={openMenuId === exam.id}
                  onClick={() =>
                    setOpenMenuId(
                      openMenuId === exam.id ? null : exam.id
                    )
                  }
                >
                  •••
                </button>

                {openMenuId === exam.id && (
                  <div className="exam-dropdown">
                    <button
                      type="button"
                      onClick={() => handleEdit(exam)}
                    >
                      ✏️ Edit examination
                    </button>
                    <button
                      type="button"
                      onClick={() => handleDelete(exam)}
                    >
                      🗑️ Delete examination
                    </button>
                  </div>
                )}
              </div>
            </div>

            <div className="exam-subject">{exam.subjectName}</div>
            <h3>{exam.title}</h3>
            <p>
              {exam.description || 'No additional instructions provided.'}
            </p>

            <div className="exam-facts">
              <span>◷ {dateLabel(exam.startsAtUtc)}</span>
              <span>▦ {exam.questionCount} questions</span>
            </div>

            <div className="exam-card-bottom">
              <div>
                <strong>{exam.totalMarks}</strong>
                <small>Total marks</small>
              </div>
              <div>
                <strong>{exam.assignedStudentCount}</strong>
                <small>Assigned</small>
              </div>
              <div>
                <strong>{exam.durationMinutes || '—'}</strong>
                <small>Minutes</small>
              </div>
            </div>

            <button
              className="table-action exam-publish-action"
              onClick={() => togglePublish(exam)}
            >
              {exam.isPublished
                ? 'Unpublish examination'
                : 'Publish examination'}
            </button>
          </article>
        ))}

        {!exams.length && !error && (
          <EmptyState
            title="No examinations yet"
            text="Create the first assessment after adding subjects and questions."
          />
        )}
      </div>
    </>
  );
}

function StudentExamsPage({ onStart, notify }) {
  const [exams, setExams] = useState([]);
  const [error, setError] = useState('');
  const [loading, setLoading] = useState(true);

  // Automatically restore an examination after page refresh.
  useEffect(() => {
    let cancelled = false;

    async function loadExams() {
      try {
        const data = await api('/exams');

        if (cancelled) return;

        setExams(data);

        // Find an examination that is already in progress.
        const ongoingExam = data.find(
          exam => exam.status === 'InProgress'
        );

        // Automatically reopen the existing attempt.
        if (ongoingExam) {
          onStart(ongoingExam);
        }

      } catch (err) {
        if (!cancelled) {
          setError(err.message);
        }
      } finally {
        if (!cancelled) {
          setLoading(false);
        }
      }
    }

    loadExams();

    return () => {
      cancelled = true;
    };
  }, [onStart]);

  function start(exam) {
    onStart(exam);
  }

  return (
    <>
      <PageIntro
        eyebrow="STUDENT WORKSPACE"
        title="Your examinations"
        description="Review assigned assessments and start when the scheduled window opens."
      />

      <div className="student-banner">
        <div className="banner-icon">✦</div>

        <div>
          <strong>One attempt. Your best work.</strong>
          <p>
            Your answers are saved as you go.
            The server controls your examination deadline.
          </p>
        </div>

        <span className="banner-count">
          {exams.length} assigned
        </span>
      </div>

      {error && <ErrorPanel message={error} />}

      {loading ? (
        <Loading />
      ) : (
        <div className="exam-grid student-exam-grid">

          {exams.map(exam => {
            const status = exam.status || 'Available';

            const available =
              status === 'Available' ||
              status === 'InProgress';

            return (
              <article
                className="exam-card student-card"
                key={exam.id}
              >
                <div className="exam-card-top">
                  <span
                    className={`exam-status ${status.toLowerCase()}`}
                  >
                    {status === 'Available'
                      ? 'Ready to start'
                      : status}
                  </span>

                  <span className="subject-dot" />
                </div>

                <div className="exam-subject">
                  {exam.subjectName}
                </div>

                <h3>{exam.title}</h3>

                <p>
                  {exam.description ||
                    'Read the instructions before beginning.'}
                </p>

                <div className="student-exam-details">
                  <div>
                    <small>STARTS</small>
                    <strong>
                      {dateLabel(exam.startsAtUtc)}
                    </strong>
                  </div>

                  <div>
                    <small>ENDS</small>
                    <strong>
                      {dateLabel(exam.endsAtUtc)}
                    </strong>
                  </div>
                </div>

                <div className="exam-card-bottom">
                  <div>
                    <strong>{exam.totalMarks}</strong>
                    <small>Marks</small>
                  </div>

                  <div>
                    <strong>
                      {exam.durationMinutes || 'Until close'}
                    </strong>
                    <small>Minutes</small>
                  </div>

                  <div>
                    <strong>{exam.questionCount}</strong>
                    <small>Questions</small>
                  </div>
                </div>

                <button
                  className={`button ${
                    available
                      ? 'button-primary'
                      : 'button-secondary'
                  } button-wide`}
                  disabled={!available}
                  onClick={() => start(exam)}
                >
                  {status === 'InProgress'
                    ? 'Resume examination'
                    : status === 'Available'
                    ? 'Enter examination'
                    : 'Not available'}

                  <span>→</span>
                </button>

              </article>
            );
          })}

          {!exams.length && (
            <EmptyState
              title="Nothing assigned yet"
              text="Your examiner's published examinations will appear here."
            />
          )}

        </div>
      )}
    </>
  );
}

function ExamWorkspace({ exam, onExit, onComplete, notify }) {
  const [attempt, setAttempt] = useState(null); const [answers, setAnswers] = useState({}); const [current, setCurrent] = useState(0)
  const [secondsLeft, setSecondsLeft] = useState(0); const [saving, setSaving] = useState(false); const [error, setError] = useState(''); const [busy, setBusy] = useState(false)
  const deadlinePerformanceRef = useRef(0)
  useEffect(() => { let cancelled = false; post(`/attempts/exams/${exam.id}/start`, {}).then(data => { if (!cancelled) { setAttempt(data); setAnswers(Object.fromEntries(data.questions.map(q => [q.id, q.selectedOptionId]).filter(x => x[1]))); const remaining = new Date(data.deadlineAtUtc).getTime() - new Date(data.serverTimeUtc).getTime(); deadlinePerformanceRef.current = performance.now() + remaining; setSecondsLeft(Math.max(0, Math.floor(remaining / 1000))) } }).catch(err => { if (!cancelled) setError(err.message) }); return () => { cancelled = true } }, [exam.id])
  const refreshAttempt = useCallback(async () => { if (!attempt) return; try { const updated = await api(`/attempts/${attempt.id}`); setAttempt(updated); const remaining = new Date(updated.deadlineAtUtc).getTime() - new Date(updated.serverTimeUtc).getTime(); deadlinePerformanceRef.current = performance.now() + remaining; setSecondsLeft(Math.max(0, Math.floor(remaining / 1000))); setAnswers(Object.fromEntries(updated.questions.map(q => [q.id, q.selectedOptionId]).filter(x => x[1]))) } catch (err) { setError(err.message) } }, [attempt])
  useEffect(() => {
    if (!attempt || attempt.status !== 'InProgress') return undefined
    const timer = window.setInterval(() => setSecondsLeft(Math.max(0, Math.floor((deadlinePerformanceRef.current - performance.now()) / 1000))), 1000)
    return () => window.clearInterval(timer)
  }, [attempt])
  const record = useCallback((eventType, details) => {
    if (!attempt || attempt.status !== 'InProgress') return
    post(`/attempts/${attempt.id}/events`, { eventType, details }).catch(() => {})
    notify(`Activity recorded: ${eventType.replace('-', ' ')}`)
  }, [attempt, notify])
  useEffect(() => {
    if (!attempt || attempt.status !== 'InProgress') return undefined
    const onVisibility = () => { if (document.visibilityState === 'hidden') record('tab-hidden', 'The examination page became hidden.') }
    const onBlur = () => record('window-blur', 'The examination window lost focus.')
    const onFullscreen = () => { if (!document.fullscreenElement) record('fullscreen-exit', 'Fullscreen mode was exited.') }
    const onCopy = e => { e.preventDefault(); record('copy', 'Copy action was attempted in the examination page.') }
    const onPaste = e => { e.preventDefault(); record('paste', 'Paste action was attempted in the examination page.') }
    const onContext = e => { e.preventDefault(); record('context-menu', 'Context menu was opened in the examination page.') }
    document.addEventListener('visibilitychange', onVisibility); window.addEventListener('blur', onBlur); document.addEventListener('fullscreenchange', onFullscreen)
    document.addEventListener('copy', onCopy); document.addEventListener('paste', onPaste); document.addEventListener('contextmenu', onContext)
    return () => { document.removeEventListener('visibilitychange', onVisibility); window.removeEventListener('blur', onBlur); document.removeEventListener('fullscreenchange', onFullscreen); document.removeEventListener('copy', onCopy); document.removeEventListener('paste', onPaste); document.removeEventListener('contextmenu', onContext) }
  }, [attempt, record])
  const submit = useCallback(async (automatic = false) => {
    if (!attempt || busy) return
    if (!automatic && !window.confirm('Submit this examination? You cannot change answers after submission.')) return
    setBusy(true)
    try { const result = await post(`/attempts/${attempt.id}/submit`, {}); if (result) onComplete(result); else { await refreshAttempt(); notify('The attempt has been finalized.') } }
    catch (err) { setError(err.message) } finally { setBusy(false) }
  }, [attempt, busy, onComplete, refreshAttempt, notify])
  useEffect(() => { if (attempt?.status === 'InProgress' && secondsLeft === 0) submit(true) }, [attempt?.status, secondsLeft, submit])
  async function choose(questionId, optionId) {
    setAnswers(prev => ({ ...prev, [questionId]: optionId })); setSaving(true); setError('')
    try { await put(`/attempts/${attempt.id}/answers`, { questionId, selectedOptionId: optionId }) }
    catch (err) { setError(err.message); await refreshAttempt() } finally { setSaving(false) }
  }
  async function enterFullscreen() {
  try {
    await document.documentElement.requestFullscreen()
  } catch {
    notify('Fullscreen is not available in this browser.')
  }
}
  if (error && !attempt) return <div className="exam-error-screen"><div className="panel"><div className="eyebrow">EXAMINATION UNAVAILABLE</div><h2>We couldn't start this attempt.</h2><p>{error}</p><button className="button button-primary" onClick={onExit}>Back to examinations</button></div></div>
  if (!attempt) return <div className="boot-screen"><div className="brand-mark large">E</div><p>Preparing your examination…</p></div>
  if (attempt.status !== 'InProgress') return <div className="exam-error-screen"><div className="panel"><div className="eyebrow">ATTEMPT FINALIZED</div><h2>This examination is no longer active.</h2><p>Your attempt has been finalized by the server. Open results to review the published score.</p><button className="button button-primary" onClick={onExit}>Return to workspace</button></div></div>
  const question = attempt.questions[current]
  const answered = Object.keys(answers).length
  return <div className="exam-workspace"><header className="exam-topbar"><div className="brand-lockup"><div className="brand-mark">E</div><div><div className="brand-name">ExamSphere</div><div className="brand-subtitle">LIVE EXAMINATION</div></div></div><div className="exam-top-title"><strong>{attempt.examTitle}</strong><span>{attempt.questions.length} questions · {exam.totalMarks} marks</span></div><div className={`countdown ${secondsLeft < 300 ? 'urgent' : ''}`}><span>TIME REMAINING</span><strong>◷ {formatTime(secondsLeft)}</strong></div><button className="button button-submit" onClick={() => submit(false)} disabled={busy}>{busy ? 'Submitting…' : 'Submit exam'} <span>→</span></button></header>
    <div className="exam-session-layout"><aside className="question-sidebar"><div className="sidebar-heading"><span>QUESTION NAVIGATOR</span><b>{current + 1}/{attempt.questions.length}</b></div><div className="question-number-grid">{attempt.questions.map((q, i) => <button key={q.id} onClick={() => setCurrent(i)} className={`${current === i ? 'current' : ''} ${answers[q.id] ? 'answered' : ''}`}>{i + 1}</button>)}</div><div className="legend"><span><i className="legend-current" />Current</span><span><i className="legend-done" />Answered</span><span><i className="legend-empty" />Unanswered</span></div><div className="progress-card"><div className="progress-label"><span>YOUR PROGRESS</span><b>{answered}/{attempt.questions.length}</b></div><div className="progress-bar"><span style={{ width: `${attempt.questions.length ? answered / attempt.questions.length * 100 : 0}%` }} /></div><p>{attempt.questions.length - answered} questions remaining</p></div><div className="monitor-note"><span>◉</span><div><strong>Integrity monitoring active</strong><small>Browser activity may be logged for examiner review.</small></div></div></aside>
      <section className="exam-question-area"><div className="exam-instructions"><span>ANSWER SAVING IS AUTOMATIC</span><span className="save-state">{saving ? '◌ Saving…' : '✓ All changes saved'}</span></div>{error && <div className="inline-error">{error}</div>}<article className="exam-question-card"><div className="question-card-meta"><span>QUESTION {String(current + 1).padStart(2, '0')}</span><div><span className={`difficulty ${question.difficulty.toLowerCase()}`}>{question.difficulty}</span><span>{question.marks} marks</span></div></div><h2>{question.text}</h2><p className="muted">Choose one answer.</p><div className="answer-choices">{question.options.map((option, i) => <button key={option.id} className={`answer-choice ${answers[question.id] === option.id ? 'selected' : ''}`} onClick={() => choose(question.id, option.id)}><span className="choice-key">{String.fromCharCode(65 + i)}</span><span>{option.text}</span><span className="choice-check">{answers[question.id] === option.id ? '✓' : ''}</span></button>)}</div></article><div className="exam-navigation"><button className="button button-secondary" onClick={() => setCurrent(x => Math.max(0, x - 1))} disabled={current === 0}>← Previous</button><div className="navigation-center"><span>{answered} of {attempt.questions.length} answered</span><button className="text-button" onClick={enterFullscreen}>Enter fullscreen ↗</button></div>{current < attempt.questions.length - 1 ? <button className="button button-primary" onClick={() => setCurrent(x => Math.min(attempt.questions.length - 1, x + 1))}>Next question →</button> : <button className="button button-primary" onClick={() => submit(false)}>Review & submit →</button>}</div></section></div>
    </div>
}

function ResultsPage({ role }) {
  const [results, setResults] = useState([])
  const [error, setError] = useState('')
  const [loading, setLoading] = useState(true)
  const [busyExamId, setBusyExamId] = useState('')

  const loadResults = useCallback(async () => {
    setError('')
    const rows = await api('/results/my')
    setResults(rows)
  }, [])

  useEffect(() => {
    loadResults().catch(err => setError(err.message)).finally(() => setLoading(false))
  }, [loadResults])

  const examGroups = useMemo(() => {
    const groups = new Map()
    for (const result of results) {
      if (!groups.has(result.examId)) {
        groups.set(result.examId, {
          examId: result.examId,
          examTitle: result.examTitle,
          results: [],
        })
      }
      groups.get(result.examId).results.push(result)
    }
    return [...groups.values()].map(group => {
      const publishedCount = group.results.filter(result => result.isPublished).length
      return {
        ...group,
        isPublished: publishedCount === group.results.length,
        publicationLabel: publishedCount === 0
          ? 'Hidden from students'
          : publishedCount === group.results.length
            ? 'Published'
            : 'Partially published',
      }
    })
  }, [results])

  async function togglePublication(group) {
    const nextState = !group.isPublished
    setBusyExamId(group.examId)
    setError('')
    try {
      await patch(`/results/exam/${group.examId}/publication`, { isPublished: nextState })
      await loadResults()
    } catch (err) {
      setError(err.message)
    } finally {
      setBusyExamId('')
    }
  }

  const isStudent = role === 'Student'
  return <>
    <PageIntro
      eyebrow="PERFORMANCE & OUTCOMES"
      title={isStudent ? 'Your results' : 'Examination results'}
      description={isStudent
        ? 'Published scores from examinations you have completed.'
        : 'Review evaluated attempts and control when students can see their results.'}
    />
    {error && <ErrorPanel message={error} />}
    {loading ? <Loading /> : <>
      {!isStudent && examGroups.length > 0 && <section className="panel result-publication-panel">
        <div className="panel-heading"><div><h3>Result publication</h3><p>Publishing makes every evaluated result for that examination visible to its students.</p></div></div>
        <div className="result-publication-list">
          {examGroups.map(group => <div className="result-publication-row" key={group.examId}>
            <div><strong>{group.examTitle}</strong><span>{group.results.length} evaluated {group.results.length === 1 ? 'result' : 'results'} · {group.publicationLabel}</span></div>
            <button className={`button ${group.isPublished ? 'button-secondary' : 'button-primary'}`} onClick={() => togglePublication(group)} disabled={busyExamId === group.examId}>
              {busyExamId === group.examId ? 'Saving…' : group.isPublished ? 'Unpublish results' : 'Publish results'}
            </button>
          </div>)}
        </div>
      </section>}

      <section className="panel table-panel">
        <div className="panel-heading"><div><h3>{isStudent ? 'Published results' : 'Evaluated attempts'}</h3><p>{results.length} {isStudent ? 'published' : 'total'} results</p></div></div>
        <div className="table-wrap"><table>
          <thead><tr><th>Examination</th>{!isStudent && <th>Student</th>}<th>Score</th><th>Percentage</th><th>Outcome</th>{!isStudent && <th>Publication</th>}<th>Date</th></tr></thead>
          <tbody>{results.map(result => <tr key={result.id}>
            <td><strong>{result.examTitle}</strong></td>
            {!isStudent && <td>{result.studentName}</td>}
            <td>{result.score} / {result.totalMarks}</td>
            <td><strong>{result.percentage}%</strong></td>
            <td><span className={`result-pill ${result.passed ? 'pass' : 'fail'}`}>{result.passed ? 'Passed' : 'Not passed'}</span></td>
            {!isStudent && <td><span className={`status-pill ${result.isPublished ? 'active' : 'inactive'}`}>{result.isPublished ? 'Published' : 'Hidden'}</span></td>}
            <td>{dateLabel(result.generatedAtUtc, false)}</td>
          </tr>)}</tbody>
        </table>
        {!results.length && <EmptyState
          title={isStudent ? 'No results published yet' : 'No evaluated attempts yet'}
          text={isStudent ? 'Your examiner has not published a result for your completed examinations yet.' : 'Results will appear here after students submit examinations.'}
        />}</div>
      </section>
    </>}
  </>
}

function ActivityPage() {
  const [events, setEvents] = useState([]); const [error, setError] = useState('')
  useEffect(() => { api('/monitoring/events').then(setEvents).catch(err => setError(err.message)) }, [])
  const counts = useMemo(() => events.reduce((acc, item) => { acc[item.eventType] = (acc[item.eventType] || 0) + 1; return acc }, {}), [events])
  return <><PageIntro eyebrow="EXAM INTEGRITY" title="Activity monitor" description="Review browser activity signals recorded during active attempts. Signals are not proof of misconduct." /><div className="activity-summary">{[['Tab hidden', counts['tab-hidden'] || 0], ['Window focus lost', counts['window-blur'] || 0], ['Fullscreen exits', counts['fullscreen-exit'] || 0], ['Copy / paste', (counts.copy || 0) + (counts.paste || 0)]].map(([label, value]) => <div className="activity-metric" key={label}><span>{label}</span><strong>{value}</strong></div>)}</div>{error && <ErrorPanel message={error} />}<section className="panel table-panel"><div className="panel-heading"><div><h3>Recent activity signals</h3><p>Latest 250 events across examinations you can access.</p></div><span className="soft-badge">{events.length} events</span></div><div className="timeline-list">{events.map(event => <div className="timeline-row" key={event.id}><div className="timeline-marker">◉</div><div className="timeline-main"><strong>{event.studentName}</strong><span>{event.eventType.replaceAll('-', ' ')} · {event.examTitle}</span><small>{event.details || 'No additional details'}</small></div><time>{dateLabel(event.occurredAtUtc)}</time></div>)}{!events.length && <EmptyState title="No activity signals" text="Browser monitoring events will be listed here during active examinations." />}</div></section></>
}

function PageIntro({ eyebrow, title, description, action }) { return <div className="page-intro"><div><div className="eyebrow">{eyebrow}</div><h2>{title}</h2><p>{description}</p></div>{action && <div>{action}</div>}</div> }
function Loading() { return <div className="loading-state"><span className="spinner" />Loading workspace data…</div> }
function ErrorPanel({ message }) { return <div className="error-panel"><strong>Something needs attention</strong><span>{message}</span></div> }
function EmptyState({ title, text }) { return <div className="empty-state"><div className="empty-icon">◇</div><strong>{title}</strong><p>{text}</p></div> }
function StatusPill({ active }) { return <span className={`status-pill ${active ? 'active' : 'inactive'}`}>{active ? 'Active' : 'Inactive'}</span> }
