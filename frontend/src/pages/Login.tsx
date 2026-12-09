import { useState, type FormEvent } from 'react'
import { api, message, setTokens, type AuthTokens } from '../services/api'
import { Brand } from '../components/Brand'

export function Login({ onLogin }: { onLogin: () => Promise<void> }) {
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const [register, setRegister] = useState(false)
  async function submit(e: FormEvent<HTMLFormElement>) {
    e.preventDefault()
    const data = new FormData(e.currentTarget)
    setBusy(true); setError('')
    try {
      const credentials = Object.fromEntries(data)
      if (register) {
        await api('/auth/register', credentials)
        setRegister(false)
      }
      const tokens = await api<AuthTokens>('/auth/login', credentials)
      setTokens(tokens)
      await onLogin()
    }
    catch (e) { setError(message(e)) }
    finally { setBusy(false) }
  }
  return <main className="entry"><section className="entrycard"><Brand/><h1>{register ? 'Tạo tài khoản' : 'Đăng nhập'}</h1>
    <form onSubmit={submit}><label>Email<input name="email" type="email" autoComplete="username" required autoFocus/></label>
    <label>Mật khẩu<input name="password" type="password" autoComplete={register ? 'new-password' : 'current-password'} required/></label>
    {register && <small>Ít nhất 6 ký tự, gồm chữ hoa, chữ thường, số và ký tự đặc biệt.</small>}
    {error && <p role="alert">{error}</p>}<button className="primary" disabled={busy}>{register ? 'Đăng ký' : 'Vào cửa hàng'}</button>
    <button type="button" disabled={busy} onClick={()=>{setRegister(!register);setError('')}}>{register ? 'Đã có tài khoản? Đăng nhập' : 'Tạo tài khoản mới'}</button></form>
  </section></main>
}
