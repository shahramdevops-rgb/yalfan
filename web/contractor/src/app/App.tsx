import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { useEffect } from 'react';
import { createBrowserRouter } from 'react-router';
import { RouterProvider } from 'react-router/dom';
import { startSession } from '../features/auth/authApi';
import { AccountPage } from '../features/account/AccountPage';
import { SettlementPage } from '../features/account/SettlementPage';
import { LoginPage } from '../features/auth/LoginPage';
import { HomePage } from '../features/home/HomePage';
import { WorkListPage } from '../features/work/WorkListPage';
import { WorkOrderPage } from '../features/work/WorkOrderPage';
import { sessionStore } from '../shared/api/client';
import { AppFrame } from './AppFrame';
import { ErrorPage } from './ErrorPage';
import { NotFoundPage } from './NotFoundPage';
import { RequireSession } from './RequireSession';

// No path here may start with /app/: those requests go to the API (ADR 0049).
const router = createBrowserRouter([
  { path: '/login', element: <LoginPage />, errorElement: <ErrorPage /> },
  {
    element: <RequireSession />,
    errorElement: <ErrorPage />,
    children: [
      {
        element: <AppFrame />,
        children: [
          // His balance and the work still with him (10.4b), his work orders (10.4c), and his account
          // and his settlements' receipts (10.4e).
          { index: true, element: <HomePage /> },
          { path: 'work', element: <WorkListPage /> },
          { path: 'work/:id', element: <WorkOrderPage /> },
          { path: 'account', element: <AccountPage /> },
          { path: 'settlements/:number', element: <SettlementPage /> },
          { path: '*', element: <NotFoundPage /> },
        ],
      },
    ],
  },
]);

const queryClient = new QueryClient({
  defaultOptions: {
    // A phone on mobile data: one retry. Unlike the panel, what he reads is read again when the
    // app comes back to the front: a phone app is resumed far more often than reloaded, and an old
    // balance would mislead him (ADR 0049). For the same reason a read with the line down fails and says so, where by
    // default it would wait without a word behind the old one, and is made again when the line is back (ADR 0094).
    queries: { retry: 1, refetchOnWindowFocus: true, networkMode: 'always', refetchOnReconnect: true },
  },
});

export function App() {
  useEffect(() => {
    // After a reload the access token is gone (it lives in memory only); the refresh cookie
    // brings a new one, or he lands on the login page; a «خروج» left pending is finished first.
    if (sessionStore.getState().status === 'loading') {
      void startSession();
    }

    // A phone may be shared: once signed out, by «خروج» or by a session the API ended, nothing
    // read for him stays in memory for whoever logs in next on it (ADR 0049).
    return sessionStore.subscribe(() => {
      if (sessionStore.getState().status === 'signedOut') {
        queryClient.clear();
      }
    });
  }, []);

  return (
    <QueryClientProvider client={queryClient}>
      <RouterProvider router={router} />
    </QueryClientProvider>
  );
}
