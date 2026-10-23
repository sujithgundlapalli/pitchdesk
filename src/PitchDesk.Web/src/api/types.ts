export interface Me {
  id: string
  email: string
  displayName: string
  isAdmin: boolean
}

export interface Profile {
  id: string
  name: string
  isDefault: boolean
  templateCount: number
  hasResume: boolean
  resumeFileName: string | null
  resumeSizeBytes: number | null
  resumeUpdatedUtc: string | null
}

export interface Template {
  id: string
  profileId: string
  profileName: string
  name: string
  subject: string
  bodyHtml: string
  isDefault: boolean
  updatedUtc: string
}

export interface EmailAccount {
  id: string
  emailAddress: string
  displayName: string
  smtpHost: string
  smtpPort: number
  useStartTls: boolean
  smtpUsername: string
  isDefault: boolean
  lastVerifiedUtc: string | null
}

export interface DuplicateHit {
  address: string
  lastSentUtc: string
  profileName: string
}

export interface BlockedHit {
  address: string
  domain: string
}

export interface SendPreflight {
  validAddresses: string[]
  invalidAddresses: string[]
  duplicates: DuplicateHit[]
  blocked: BlockedHit[]
  recipientCount: number
  sentInLast24Hours: number
  dailyCap: number
  overCap: boolean
}

export interface SendFailure {
  address: string
  error: string
}

export interface SendResult {
  sent: number
  failed: number
  hadResume: boolean
  failures: SendFailure[]
}

export interface HistoryItem {
  id: string
  sentUtc: string
  fromAddress: string
  profileName: string
  templateName: string
  toAddresses: string
  ccAddresses: string | null
  bccAddresses: string | null
  recipientCount: number
  subject: string
  wasEdited: boolean
  hadResume: boolean
  status: string
  errorMessage: string | null
}

export interface HistoryPage {
  items: HistoryItem[]
  total: number
  page: number
  pageSize: number
}

export interface AccessRequest {
  id: string
  email: string
  note: string | null
  status: string
  requestedUtc: string
  handledUtc: string | null
  handledBy: string | null
}

export interface AdminUser {
  id: string
  email: string
  displayName: string
  isActive: boolean
  isAdmin: boolean
  profileCount: number
  sentCount: number
  createdUtc: string
  lastLoginUtc: string | null
}

export interface Position {
  id: string
  name: string
  recruiterEmail: string
  profileId: string | null
  profileName: string | null
  status: string
  emailCount: number
  firstContactedUtc: string | null
  lastContactedUtc: string | null
  createdUtc: string
  closedUtc: string | null
  closingNote: string | null
}

export interface PositionEmail {
  id: string
  sentUtc: string
  subject: string
  templateName: string
  status: string
  errorMessage: string | null
  wasEdited: boolean
  hadResume: boolean
}

export interface BlockedDomain {
  id: string
  domain: string
  note: string | null
  createdUtc: string
}

export interface BlockedDomainAddResult {
  added: BlockedDomain[]
  alreadyBlocked: string[]
  rejected: string[]
}
