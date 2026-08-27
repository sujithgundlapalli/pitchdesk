import { PublicClientApplication, type Configuration } from '@azure/msal-browser'
import type { RuntimeConfig } from './config'

let instance: PublicClientApplication | null = null
let apiScope = ''

export async function createMsal(config: RuntimeConfig): Promise<PublicClientApplication> {
  // ciamlogin.com is not one of MSAL's built-in authorities, so it has to be
  // declared explicitly or every sign-in fails validation.
  const authorityHost = new URL(config.authority).hostname

  const options: Configuration = {
    auth: {
      clientId: config.spaClientId,
      authority: config.authority,
      knownAuthorities: [authorityHost],
      redirectUri: window.location.origin,
      postLogoutRedirectUri: window.location.origin,
      navigateToLoginRequestUrl: false,
    },
    cache: {
      cacheLocation: 'sessionStorage',
      storeAuthStateInCookie: false,
    },
  }

  instance = new PublicClientApplication(options)
  await instance.initialize()
  await instance.handleRedirectPromise()

  const accounts = instance.getAllAccounts()
  if (accounts.length > 0) instance.setActiveAccount(accounts[0])

  apiScope = config.scope
  return instance
}

export function getMsal(): PublicClientApplication {
  if (!instance) throw new Error('MSAL has not been initialised yet.')
  return instance
}

export function getApiScope(): string {
  return apiScope
}

export async function signIn(): Promise<void> {
  await getMsal().loginRedirect({ scopes: [apiScope] })
}

export async function signOut(): Promise<void> {
  const msal = getMsal()
  await msal.logoutRedirect({ account: msal.getActiveAccount() ?? undefined })
}
