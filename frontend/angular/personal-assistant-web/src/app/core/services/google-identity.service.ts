import { Injectable } from '@angular/core'

const SCRIPT_URL = 'https://accounts.google.com/gsi/client'

interface GoogleAccountsId {
  initialize(config: { client_id: string; callback: (response: { credential: string }) => void }): void
  renderButton(parent: HTMLElement, options: Record<string, string | number>): void
}

declare const google: { accounts: { id: GoogleAccountsId } }

/** Loads Google Identity Services on demand and renders its sign-in button. */
@Injectable({ providedIn: 'root' })
export class GoogleIdentityService {
  private script?: Promise<void>

  async renderButton(parent: HTMLElement, clientId: string, onCredential: (credential: string) => void) {
    await this.loadScript()
    google.accounts.id.initialize({ client_id: clientId, callback: (r) => onCredential(r.credential) })
    google.accounts.id.renderButton(parent, { theme: 'outline', size: 'large', text: 'signin_with', width: 320 })
  }

  private loadScript(): Promise<void> {
    this.script ??= new Promise<void>((resolve, reject) => {
      const element = document.createElement('script')
      element.src = SCRIPT_URL
      element.async = true
      element.onload = () => resolve()
      element.onerror = () => {
        this.script = undefined
        element.remove()
        reject(new Error('Could not load Google Identity Services'))
      }
      document.head.appendChild(element)
    })

    return this.script
  }
}
