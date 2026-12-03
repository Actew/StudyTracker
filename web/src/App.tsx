import { ArrowRightStartOnRectangleIcon, Bars3Icon, XMarkIcon } from '@heroicons/react/20/solid'
import { BookOpenIcon, ClockIcon, HomeIcon, TagIcon, TrashIcon } from '@heroicons/react/24/outline'
import { useState } from 'react'
import { BrowserRouter, Navigate, NavLink, Outlet, Route, Routes } from 'react-router'
import AuthProvider from './AuthProvider'
import { useAuth } from './auth'
import { Logo } from './components'
import CategoriesPage from './pages/CategoriesPage'
import DashboardPage from './pages/DashboardPage'
import DeletedPage from './pages/DeletedPage'
import HistoryPage from './pages/HistoryPage'
import LoginPage from './pages/LoginPage'
import RegisterPage from './pages/RegisterPage'
import StudiesPage from './pages/StudiesPage'

const navigation = [
  { to: '/', label: 'Dashboard', icon: HomeIcon },
  { to: '/studies', label: 'Studies', icon: BookOpenIcon },
  { to: '/categories', label: 'Categories', icon: TagIcon },
  { to: '/history', label: 'History', icon: ClockIcon },
  { to: '/deleted', label: 'Deleted', icon: TrashIcon },
]

function Sidebar({ onNavigate }: { onNavigate?: () => void }) {
  const { user, logout } = useAuth()

  return (
    <nav className="flex h-full flex-col p-4">
      <div className="px-2 py-1">
        <Logo />
      </div>
      <div className="mt-8 flex flex-col gap-1">
        {navigation.map(({ to, label, icon: Icon }) => (
          <NavLink
            key={to}
            to={to}
            end={to === '/'}
            onClick={onNavigate}
            className={({ isActive }) =>
              `flex items-center gap-3 rounded-lg px-3 py-2.5 text-base font-medium ${
                isActive ? 'bg-zinc-950/5 text-zinc-950' : 'text-zinc-600 hover:bg-zinc-950/5 hover:text-zinc-950'
              }`
            }
          >
            <Icon className="size-6 shrink-0 text-zinc-500" />
            {label}
          </NavLink>
        ))}
      </div>
      <div className="mt-auto border-t border-zinc-950/5 pt-4">
        <div className="flex items-center gap-3 px-2">
          <span className="flex size-10 shrink-0 items-center justify-center rounded-full bg-indigo-100 text-base font-semibold text-indigo-700">
            {user?.firstName.charAt(0)}
            {user?.lastName.charAt(0)}
          </span>
          <span className="min-w-0">
            <span className="block truncate text-base font-medium text-zinc-950">
              {user?.firstName} {user?.lastName}
            </span>
            <span className="block truncate text-sm text-zinc-500">{user?.email}</span>
          </span>
        </div>
        <button
          type="button"
          onClick={() => void logout()}
          className="mt-3 flex w-full items-center gap-3 rounded-lg px-3 py-2.5 text-base font-medium text-zinc-600 hover:bg-zinc-950/5 hover:text-zinc-950"
        >
          <ArrowRightStartOnRectangleIcon className="size-5 text-zinc-500" />
          Sign out
        </button>
      </div>
    </nav>
  )
}

function Layout() {
  const { user } = useAuth()
  const [menuOpen, setMenuOpen] = useState(false)
  if (!user) return <Navigate to="/login" replace />

  return (
    <div className="min-h-svh">
      <aside className="fixed inset-y-0 left-0 hidden w-72 lg:block">
        <Sidebar />
      </aside>

      <header className="flex items-center gap-3 border-b border-zinc-950/5 px-4 py-3 lg:hidden">
        <button
          type="button"
          onClick={() => setMenuOpen(true)}
          className="-m-1 rounded-md p-1.5 text-zinc-700 hover:bg-zinc-950/5"
          aria-label="Open navigation"
        >
          <Bars3Icon className="size-6" />
        </button>
        <Logo />
      </header>

      {menuOpen && (
        <div className="fixed inset-0 z-40 lg:hidden">
          <div className="absolute inset-0 bg-zinc-950/25" onClick={() => setMenuOpen(false)} aria-hidden="true" />
          <div className="absolute inset-y-2 left-2 w-full max-w-80 rounded-xl bg-white shadow-lg ring-1 ring-zinc-950/10">
            <button
              type="button"
              onClick={() => setMenuOpen(false)}
              className="absolute top-4 right-4 rounded-md p-1 text-zinc-500 hover:bg-zinc-950/5"
              aria-label="Close navigation"
            >
              <XMarkIcon className="size-5" />
            </button>
            <Sidebar onNavigate={() => setMenuOpen(false)} />
          </div>
        </div>
      )}

      <div className="lg:pt-2 lg:pr-2 lg:pl-72">
        <main className="min-h-[calc(100svh-0.5rem)] p-6 lg:rounded-xl lg:bg-white lg:p-10 lg:shadow-sm lg:ring-1 lg:ring-zinc-950/5">
          <div className="mx-auto max-w-6xl">
            <Outlet />
          </div>
        </main>
      </div>
    </div>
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
            <Route path="history" element={<HistoryPage />} />
            <Route path="deleted" element={<DeletedPage />} />
          </Route>
          <Route path="*" element={<Navigate to="/" replace />} />
        </Routes>
      </BrowserRouter>
    </AuthProvider>
  )
}
