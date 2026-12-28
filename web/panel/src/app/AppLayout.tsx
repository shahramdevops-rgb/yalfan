import { useQueryClient } from '@tanstack/react-query';
import { useEffect, useState } from 'react';
import { NavLink, Outlet, useLocation } from 'react-router';
import { logout } from '../features/auth/authApi';
import { useSession } from '../features/auth/useSession';
import { maySeeMoney, moneyAddress } from '../features/money/money';
import { formatWeekdayDate } from '@yalfan/shared/format/dates';
import { t, type MessageKey } from '../shared/i18n/fa';
import { Drawer } from '../shared/ui/Dialog';
import {
  BagIcon,
  CloseIcon,
  ContractorsIcon,
  HelpIcon,
  HomeIcon,
  IssueIcon,
  KeyIcon,
  ListIcon,
  LogoutIcon,
  MaterialsIcon,
  MenuIcon,
  MessageIcon,
  MoneyIcon,
  OrdersIcon,
  ReceiveIcon,
  ReportsIcon,
  StagesIcon,
  StoreIcon,
  WorkersIcon,
} from '../shared/ui/icons';
import { BagMark } from '@yalfan/shared/ui/BagMark';

const isOwner = (role: string | undefined) => role === 'owner';

// The sidebar grows one item per module as the phases land (docs/ROADMAP.md).
const navigation: {
  to: string;
  label: MessageKey;
  icon: typeof HomeIcon;
  /** Who sees the item; every staff role when nothing is said. The API refuses the others. */
  seenBy?: (role: string | undefined) => boolean;
}[] = [
  { to: '/', label: 'nav.dashboard', icon: HomeIcon },
  // The production orders first: they are the day's work (2.1b).
  { to: '/orders', label: 'nav.orders', icon: OrdersIcon },
  // Giving work out is the day's other half, one tap from anywhere (decided on the plan of 2.9).
  { to: '/work-orders/new', label: 'nav.issue', icon: IssueIcon },
  // And taking it back, the moment it arrives (decided on the plan of 2.9b).
  { to: '/work-orders/receive', label: 'nav.receive', icon: ReceiveIcon },
  // What is late, owed and badly done, read daily, so above the records the work is built on (2.11b);
  // for every role, as the reports' API is (ADR 0043 point 7).
  { to: '/reports', label: 'nav.reports', icon: ReportsIcon },
  // The workshop's own accounts, looked at daily too, by the owner and the manager alone (7.1b, ADR 0093).
  { to: moneyAddress, label: 'nav.money', icon: MoneyIcon, seenBy: maySeeMoney },
  { to: '/models', label: 'nav.models', icon: BagIcon },
  // The photos of the store's first page, after the models whose bags fill the rest of it (11.4h).
  { to: '/store', label: 'nav.store', icon: StoreIcon },
  // What the bags are made from, after the bags themselves (6.1).
  { to: '/materials', label: 'nav.materials', icon: MaterialsIcon },
  { to: '/contractors', label: 'nav.contractors', icon: ContractorsIcon },
  { to: '/workers', label: 'nav.workers', icon: WorkersIcon },
  { to: '/lists', label: 'nav.lists', icon: ListIcon },
  { to: '/stages', label: 'nav.stages', icon: StagesIcon },
  // Only an owner turns the SMS on and off and reads what was sent (ADR 0055).
  { to: '/sms', label: 'nav.sms', icon: MessageIcon, seenBy: isOwner },
  // Only an owner manages users (ADR 0012).
  { to: '/users', label: 'nav.users', icon: KeyIcon, seenBy: isOwner },
  // Last, where a person looks once the rest does not say what to do (3.5b).
  { to: '/help', label: 'nav.help', icon: HelpIcon },
];

/** Tailwind's `lg`, where the sidebar stands beside the page and the menu button goes. */
const desktopWidth = '(min-width: 64rem)';

/**
 * The frame of every page behind the login. The sidebar sits on the inline start, which is the
 * right in a right-to-left page; on a phone it becomes a drawer, because the owner checks the
 * panel on his phone.
 */
export function AppLayout() {
  const location = useLocation();

  // The drawer stays open only on the page where it was opened, so a tap on one of its links
  // closes it by itself, without an effect and its extra render.
  const [menuOpenedOn, setMenuOpenedOn] = useState<string | null>(null);
  const menuOpen = menuOpenedOn === location.pathname;
  const closeMenu = () => setMenuOpenedOn(null);

  // A phone or tablet turned sideways to the desktop's width shows the sidebar itself: the drawer
  // closes, so it does not stay over a page it leaves inert.
  useEffect(() => {
    if (!menuOpen) {
      return;
    }

    const wide = window.matchMedia(desktopWidth);
    const closeWhenWide = () => {
      if (wide.matches) {
        setMenuOpenedOn(null);
      }
    };
    wide.addEventListener('change', closeWhenWide);
    return () => wide.removeEventListener('change', closeWhenWide);
  }, [menuOpen]);

  return (
    <div className="min-h-dvh lg:flex">
      <aside className="hidden w-64 shrink-0 border-e border-line bg-surface lg:block print:hidden">
        <Sidebar />
      </aside>

      {/* The drawer is the browser's own dialog (ADR 0030): Escape and a tap beside it close it,
          the focus stays inside it, and goes back to the menu button when it closes. */}
      {menuOpen && (
        <Drawer label={t('nav.menu')} onClose={closeMenu}>
          <div className="relative h-full">
            <button
              type="button"
              className="absolute end-3 top-4 rounded-lg p-2 text-muted hover:bg-fill focus-visible:outline-2 focus-visible:outline-brand"
              aria-label={t('nav.closeMenu')}
              onClick={closeMenu}
            >
              <CloseIcon />
            </button>
            <Sidebar />
          </div>
        </Drawer>
      )}

      <div className="flex min-w-0 flex-1 flex-col">
        <Header onOpenMenu={() => setMenuOpenedOn(location.pathname)} />
        <main className="flex-1 px-4 py-6 lg:px-8">
          <Outlet />
        </main>
      </div>
    </div>
  );
}

function Sidebar() {
  const session = useSession();
  const role = session.status === 'signedIn' ? session.user.role : undefined;
  const items = navigation.filter(({ seenBy }) => seenBy?.(role) ?? true);

  return (
    <nav className="flex h-full flex-col gap-6 p-4">
      <div className="flex items-center gap-3 px-2 py-1">
        <BagMark />
        <div>
          <p className="leading-tight font-bold">{t('app.name')}</p>
          <p className="text-xs text-muted">{t('app.subtitle')}</p>
        </div>
      </div>
      <ul className="flex flex-col gap-1">
        {items.map(({ to, label, icon: Icon }) => (
          <li key={to}>
            <NavLink
              to={to}
              // Only the dashboard needs an exact match; a module stays marked on its inner pages.
              end={to === '/'}
              className={({ isActive }) =>
                `flex items-center gap-3 rounded-lg px-3 py-2.5 text-base transition-colors ${
                  isActive ? 'bg-brand-soft font-medium text-brand-strong' : 'text-label hover:bg-fill'
                }`
              }
            >
              <Icon />
              {t(label)}
            </NavLink>
          </li>
        ))}
      </ul>
    </nav>
  );
}

function Header({ onOpenMenu }: { onOpenMenu: () => void }) {
  const session = useSession();
  const queryClient = useQueryClient();
  const [leaving, setLeaving] = useState(false);
  const user = session.status === 'signedIn' ? session.user : null;

  async function signOut() {
    setLeaving(true);
    await logout();
    // Nothing of this user's data stays in memory for the next one on the same PC.
    queryClient.clear();
  }

  return (
    <header className="flex h-16 items-center gap-3 border-b border-line bg-surface px-4 lg:px-8 print:hidden">
      <button
        type="button"
        className="-ms-2 rounded-lg p-2 text-body hover:bg-fill lg:hidden"
        aria-label={t('nav.openMenu')}
        onClick={onOpenMenu}
      >
        <MenuIcon />
      </button>

      <p className="hidden text-sm text-muted sm:block">{t('header.today', { date: formatWeekdayDate(new Date()) })}</p>

      <div className="ms-auto flex items-center gap-3">
        {user && (
          <div className="text-end leading-tight">
            <p className="text-sm font-medium">{user.fullName}</p>
            <p className="text-xs text-muted">{t(`role.${user.role}`)}</p>
          </div>
        )}
        <button
          type="button"
          onClick={() => void signOut()}
          disabled={leaving}
          className="flex items-center gap-1.5 rounded-lg px-3 py-2 text-sm text-body ring-1 ring-line hover:bg-subtle disabled:opacity-50"
        >
          <LogoutIcon />
          <span className="hidden sm:inline">{t('header.logout')}</span>
        </button>
      </div>
    </header>
  );
}
