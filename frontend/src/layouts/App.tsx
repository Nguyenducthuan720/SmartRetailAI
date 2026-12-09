import { useEffect, useState } from 'react'
import { api, clearTokens, hasToken, message } from '../services/api'
import type { Tenant, Branch } from '../types/retail'
import { Brand } from '../components/Brand'
import { Login } from '../pages/Login'
import { Workspace } from '../pages/Workspace'
import { Staff } from '../pages/Staff'

export function App() {
  const [tenants, setTenants] = useState<Tenant[] | null>(null)
  const [tenant, setTenant] = useState('')
  const [branches, setBranches] = useState<Branch[]>([])
  const [branch, setBranch] = useState('')
  const [screen, setScreen] = useState('Tổng quan')
  const [error, setError] = useState('')
  const [loading, setLoading] = useState(true)
  const [creating, setCreating] = useState(false)
  const [loadingBranches, setLoadingBranches] = useState(false)
  const [ownerTenant,setOwnerTenant] = useState('')
  async function loadTenants() {
    const list = await api<Tenant[]>('/tenants/me')
    setTenants(list); setTenant(list[0]?.id || ''); setError('');setScreen('Tổng quan');setOwnerTenant('')
  }
  useEffect(() => {
    const end = () => { setTenants(null); setTenant(''); setBranches([]); setBranch(''); setError('') }
    window.addEventListener('session-ended', end)
    if (hasToken()) {
      loadTenants().catch(() => {}).finally(() => setLoading(false))
    } else {
      setLoading(false)
    }
    return () => window.removeEventListener('session-ended', end)
  }, [])
  useEffect(() => {
    if (!tenant) return
    const ctl = new AbortController()
    setLoadingBranches(true)
    setBranches([]); setBranch(''); setError('')
    const options = {tenantId:tenant,signal:ctl.signal}
    setOwnerTenant('')
    Promise.all([api<Branch[]>('/branches',undefined,options),api<{isOwner:boolean}>('/tenants/'+tenant,undefined,options)])
      .then(([rows,detail]) => {
        if(ctl.signal.aborted) return
        setBranches(rows); setBranch(rows[0]?.id || '');setOwnerTenant(detail.isOwner ? tenant : '')
      })
      .catch(e => { if (!ctl.signal.aborted) setError(message(e)) })
      .finally(() => { if (!ctl.signal.aborted) setLoadingBranches(false) })
    return () => ctl.abort()
  }, [tenant])
  if (loading) return <main className="entry">Đang mở cửa hàng…</main>
  if (!tenants) return <Login onLogin={loadTenants}/>
  const location = branches.find(b => b.id === branch)
  const owner = !!tenant && ownerTenant===tenant
  const screens = ['Tổng quan','Đơn hàng','Tồn kho','Doanh thu',...(owner?['Nhân viên']:[])]
  return <div className="shell"><aside><Brand/><nav>{screens.map((name,i) =>
    <button key={name} aria-current={screen === name ? 'page' : undefined} onClick={() => setScreen(name)}>
      <span aria-hidden="true">{['◫','▤','▦','▥','♙'][i]}</span>{name}</button>)}</nav>
    <button className="logout" onClick={async () => { try { await api('/auth/logout', {}); clearTokens(); window.dispatchEvent(new Event('session-ended')) } catch(e) {setError(message(e))} }}>Đăng xuất</button></aside>
    <main className="main"><header className="top"><label>Doanh nghiệp<select value={tenant} onChange={e => {setBranches([]);setBranch('');setScreen('Tổng quan');setTenant(e.target.value)}}>{tenants.map(t => <option key={t.id} value={t.id}>{t.name}</option>)}</select></label>
    <label>Chi nhánh<select value={branch} onChange={e => setBranch(e.target.value)}>{branches.map(b => <option key={b.id} value={b.id}>{b.name}</option>)}</select></label></header>
    {error && <p role="alert">{error}</p>}{location && owner && screen==='Nhân viên' ? <Staff key={tenant+branch} tenant={tenant} branch={location}/> :
    location ? <Workspace key={tenant + branch} tenant={tenant} branch={location} branches={branches} screen={screen} owner={owner}/> :
    loadingBranches ? <p className="empty">Đang tải chi nhánh…</p> :
    tenant && !owner ? <p className="empty">Bạn chưa được cấp quyền tại chi nhánh nào. Liên hệ chủ doanh nghiệp để được phân công.</p> :
    <form key={tenant} className="panel" onSubmit={async e=>{
      e.preventDefault()
      const name=String(new FormData(e.currentTarget).get('name') || '').trim()
      if (!name) return
      setCreating(true); setError('')
      try {
        if (!tenant) {
          const created=await api<Tenant>('/tenants',{name})
          setTenants([created]);setTenant(created.id)
        } else {
          const created=await api<Branch>('/branches',{name},{tenantId:tenant})
          setBranches([created]);setBranch(created.id)
        }
      } catch(err){setError(message(err))} finally{setCreating(false)}
    }}><h1>{tenant ? 'Chi nhánh đầu tiên' : 'Doanh nghiệp của bạn'}</h1>
    <label>{tenant ? 'Tên chi nhánh' : 'Tên doanh nghiệp'}<input name="name" required maxLength={200}/></label>
    <button className="primary" disabled={creating}>{tenant ? 'Tạo chi nhánh' : 'Tạo doanh nghiệp'}</button></form>}</main></div>
}
