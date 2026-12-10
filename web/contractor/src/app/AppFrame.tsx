import { BagMark } from '@yalfan/shared/ui/BagMark';
import { Button } from '@yalfan/shared/ui/Button';
import { Outlet, ScrollRestoration } from 'react-router';
import { logout } from '../features/auth/authApi';
import { t } from '../shared/i18n/fa';

/**
 * The app's frame: the workshop's mark and name, and «خروج» for a phone that is shared, which
 * signs out at once, network or not (ADR 0049 point 9). No menu: the home is the app, and its few
 * other screens open from it (10.4c). One narrow column, the phone's, also on a wider screen. A page
 * opens at its top, and the one he goes back to where he left it (ADR 0050).
 */
export function AppFrame() {
  return (
    <div className="min-h-dvh">
      <header className="border-b border-line bg-surface">
        <div className="mx-auto flex h-14 max-w-lg items-center justify-between px-4">
          <div className="flex items-center gap-2">
            <BagMark className="size-8" />
            <span className="text-lg font-bold text-ink">{t('app.name')}</span>
          </div>
          <Button variant="link" onClick={logout}>
            {t('header.logout')}
          </Button>
        </div>
      </header>
      <main className="mx-auto max-w-lg px-4 py-6">
        <Outlet />
      </main>
      <ScrollRestoration />
    </div>
  );
}
