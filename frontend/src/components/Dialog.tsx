import { useEffect, useRef, type ReactNode } from 'react'

export function Dialog({ title, close, children, busy }: { title:string; close:()=>void; children:ReactNode; busy:boolean }) {
  const ref = useRef<HTMLDialogElement>(null)
  useEffect(() => { ref.current?.showModal() }, [])
  return <dialog ref={ref} aria-labelledby="dialog-title" onCancel={e => { e.preventDefault(); if(!busy) close() }}>
    <div className="dialog-head"><h2 id="dialog-title">{title}</h2><button type="button" aria-label="Đóng" disabled={busy} onClick={close}>×</button></div>{children}
  </dialog>
}
