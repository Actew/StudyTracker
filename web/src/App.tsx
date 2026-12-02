import { BrowserRouter, Navigate, NavLink, Outlet, Route, Routes } from 'react-router'
import AuthProvider from './AuthProvider'
import { useAuth } from './auth'
import { Button } from './components'
import CategoriesPage from './pages/CategoriesPage'
import DashboardPage from './pages/DashboardPage'
import LoginPage from './pages/LoginPage'
import RegisterPage from './pages/RegisterPage'
import StudiesPage from './pages/StudiesPage'

function navClass({ isActive }: { isActive: boolean }) {
  return `text-sm font-semibold underline-offset-[6px] ${
    isActive ? 'underline decoration-marker decoration-4' : 'text-ink-soft hover:text-ink'
  }`
}

function Layout() {
  const { user, logout } = useAuth()
  if (!user) return <Navigate to="/login" replace />

  return (
    <>
      <header className="border-b border-rule bg-white">
        <nav className="mx-auto flex max-w-5xl flex-wrap items-center gap-x-6 gap-y-2 px-6 py-4">
          <span className="font-serif text-[1.3125rem] font-semibold">StudyTracker</span>
          <NavLink to="/" end className={navClass}>
            Dashboard
          </NavLink>
          <NavLink to="/studies" className={navClass}>
            Studies
          </NavLink>
          <NavLink to="/categories" className={navClass}>
            Categories
          </NavLink>
          <div className="ml-auto flex items-center gap-4">
            <span className="hidden text-sm text-ink-soft sm:inline">{user.firstName}</span>
            <Button variant="secondary" onClick={() => void logout()}>
              Sign out
            </Button>
          </div>
        </nav>
      </header>
      <main className="mx-auto max-w-5xl px-6 py-10">
        <Outlet />
      </main>
    </>
  )
}

export default function App() {
  return (
    <AuthProvider>
      <BrowserRouter>
        <Routes>
          <Route path="/login" element={<LoginPage />} />
          <Route path="/register" element={<RegisterPage />} />
          <Route element={<Layout />}>
            <Route index element={<DashboardPage />} />
            <Route path="studies" element={<StudiesPage />} />
            <Route path="categories" element={<CategoriesPage />} />
          </Route>
          <Route path="*" element={<Navigate to="/" replace />} />
        </Routes>
      </BrowserRouter>
    </AuthProvider>
  )
}
