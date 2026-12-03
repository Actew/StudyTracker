export interface User {
  id: number
  firstName: string
  lastName: string
  email: string
}

export interface AuthResponse {
  accessToken: string
  expiresAt: string
  user: User
}

export interface Category {
  id: number
  categoryName: string
  categoryDescription: string
}

export interface Study {
  id: number
  title: string
  description: string | null
  targetMinutes: number
  isCompleted: boolean
  isArchived: boolean
  categoryId: number
  categoryName: string
  totalFocusedMinutes: number
}

export interface StudySession {
  id: number
  studyId: number
  studyTitle: string
  focusedMinutes: number
  sessionDate: string
}

export interface DeletedStudySession extends StudySession {
  deletedAt: string
}

export interface HistoryEntry {
  id: number
  subject: 'Category' | 'Study' | 'Session'
  action: 'Created' | 'Updated' | 'Completed' | 'Archived' | 'Restored' | 'Deleted' | 'Logged'
  title: string
  minutes: number | null
  createdAt: string
}

export interface PagedResult<T> {
  items: T[]
  pageNumber: number
  pageSize: number
  totalCount: number
  totalPages: number
}

export interface PeriodStats {
  totalSessions: number
  totalFocusedMinutes: number
  totalStudies: number
  totalTargetMinutes: number
  focusRate: number
}

export interface CategoryStats {
  categoryId: number
  categoryName: string
  totalStudies: number
  totalTargetMinutes: number
  totalFocusedMinutes: number
}
