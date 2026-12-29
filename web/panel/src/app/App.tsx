import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { useEffect } from 'react';
import { createBrowserRouter, Navigate } from 'react-router';
import { RouterProvider } from 'react-router/dom';
import { LoginPage } from '../features/auth/LoginPage';
import { CatalogListsPage } from '../features/catalog/CatalogListsPage';
import { ModelPage } from '../features/catalog/ModelPage';
import { ModelsPage } from '../features/catalog/ModelsPage';
import { NewModelPage } from '../features/catalog/NewModelPage';
import { StoreFrontPage } from '../features/catalog/StoreFrontPage';
import { DashboardPage } from '../features/dashboard/DashboardPage';
import { HelpPage } from '../features/help/HelpPage';
import { HelpTopicPage } from '../features/help/HelpTopicPage';
import { HistoryPage } from '../features/history/HistoryPage';
import { MaterialPage } from '../features/inventory/MaterialPage';
import { MaterialsPage } from '../features/inventory/MaterialsPage';
import { NewMaterialPage } from '../features/inventory/NewMaterialPage';
import { AccountPage } from '../features/ledger/AccountPage';
import { ExpenseCategoriesPage } from '../features/money/ExpenseCategoriesPage';
import { MoneyAccountPage } from '../features/money/MoneyAccountPage';
import { MoneyAccountsPage } from '../features/money/MoneyAccountsPage';
import { NewMoneyAccountPage } from '../features/money/NewMoneyAccountPage';
import { SpendingPage } from '../features/money/SpendingPage';
import { NewPartyPage } from '../features/parties/NewPartyPage';
import { PartyListPage } from '../features/parties/PartyListPage';
import { PartyPage } from '../features/parties/PartyPage';
import { IssuePage } from '../features/production/IssuePage';
import { NewOrderPage } from '../features/production/NewOrderPage';
import { OrderPage } from '../features/production/OrderPage';
import { OrdersPage } from '../features/production/OrdersPage';
import { ReceivePage } from '../features/production/ReceivePage';
import { StagesPage } from '../features/production/StagesPage';
import { WorkOrderPage } from '../features/production/WorkOrderPage';
import { ReportsPage } from '../features/reports/ReportsPage';
import { SmsPage } from '../features/sms/SmsPage';
import { UsersPage } from '../features/users/UsersPage';
import { sessionStore } from '../shared/api/client';
import { Toaster } from '../shared/ui/Toaster';
import { AppLayout } from './AppLayout';
import { ErrorPage } from './ErrorPage';
import { NotFoundPage } from './NotFoundPage';
import { RequireSession } from './RequireSession';

// No path here may start with /panel/: those requests go to the API (ADR 0014).
const router = createBrowserRouter([
  { path: '/login', element: <LoginPage />, errorElement: <ErrorPage /> },
  {
    element: <RequireSession />,
    errorElement: <ErrorPage />,
    children: [
      {
        element: <AppLayout />,
        children: [
          { index: true, element: <DashboardPage /> },
          // The production orders (ADR 0034), the day's work.
          { path: 'orders', element: <OrdersPage /> },
          { path: 'orders/new', element: <NewOrderPage /> },
          { path: 'orders/:id', element: <OrderPage /> },
          // One part of the order given out (2.12b): the steps of giving work out, the job known. A key
          // for each of the two ways in, so nothing said on one is still there on the other.
          { path: 'orders/:id/give', element: <IssuePage key="order" way="order" /> },
          // Giving work out, taking it back (2.9, 2.9b), and one work order's own page.
          { path: 'work-orders/new', element: <IssuePage key="contractor" way="contractor" /> },
          { path: 'work-orders/receive', element: <ReceivePage /> },
          { path: 'work-orders/:id', element: <WorkOrderPage /> },
          // The contractors' reports (2.11b, ADR 0043), a tab each in the address; for every staff role.
          { path: 'reports', element: <Navigate to="/reports/work-out" replace /> },
          { path: 'reports/:tab', element: <ReportsPage /> },
          // The workshop's own bank accounts and cash (7.1b, ADR 0093): «not found» to anyone but the owner and
          // the manager, and the API refuses them.
          { path: 'money', element: <MoneyAccountsPage /> },
          { path: 'money/new', element: <NewMoneyAccountPage /> },
          // What its money goes on (7.3, ADR 0096), a tab of the same page.
          { path: 'money/categories', element: <ExpenseCategoriesPage /> },
          { path: 'money/spending', element: <SpendingPage /> },
          { path: 'money/:id', element: <MoneyAccountPage /> },
          { path: 'models', element: <ModelsPage /> },
          { path: 'models/new', element: <NewModelPage /> },
          { path: 'models/:id', element: <ModelPage /> },
          // Owner only, like the users screen: the change history of a record (ADR 0027).
          { path: 'models/:id/history', element: <HistoryPage key="models" kind="models" /> },
          // The photos of the store's first page (11.4h, ADR 0087), for every staff role.
          { path: 'store', element: <StoreFrontPage /> },
          // What the workshop buys and uses up (6.1, ADR 0004).
          { path: 'materials', element: <MaterialsPage /> },
          { path: 'materials/new', element: <NewMaterialPage /> },
          { path: 'materials/:id', element: <MaterialPage /> },
          // The key gives each list its own page state: without it, going from one list to the
          // other would keep the search box's text and send it to the other list.
          { path: 'contractors', element: <PartyListPage key="contractors" kind="contractors" /> },
          { path: 'contractors/new', element: <NewPartyPage key="contractors" kind="contractors" /> },
          { path: 'contractors/:id', element: <PartyPage key="contractors" kind="contractors" /> },
          // His account (2.10): the panel's money goes through it.
          { path: 'contractors/:id/account', element: <AccountPage /> },
          { path: 'contractors/:id/history', element: <HistoryPage key="contractors" kind="contractors" /> },
          { path: 'workers', element: <PartyListPage key="workers" kind="workers" /> },
          { path: 'workers/new', element: <NewPartyPage key="workers" kind="workers" /> },
          { path: 'workers/:id', element: <PartyPage key="workers" kind="workers" /> },
          { path: 'workers/:id/history', element: <HistoryPage key="workers" kind="workers" /> },
          { path: 'lists', element: <Navigate to="/lists/fabrics" replace /> },
          { path: 'lists/:kind', element: <CatalogListsPage /> },
          { path: 'stages', element: <StagesPage /> },
          // Owner only, like the users: the SMS switches and the messages sent (ADR 0055).
          { path: 'sms', element: <SmsPage /> },
          // Owner only: the page shows «not found» to anyone else, and the API refuses them.
          { path: 'users', element: <UsersPage /> },
          // The how-to, a page per job (3.5b, ADR 0091), for every staff role.
          { path: 'help', element: <HelpPage /> },
          { path: 'help/:slug', element: <HelpTopicPage /> },
          { path: '*', element: <NotFoundPage /> },
        ],
      },
    ],
  },
]);

const queryClient = new QueryClient({
  defaultOptions: {
    // An office PC on a slow line: one retry, and no refetch on every window switch. A read with the line down fails and
    // says so: by default the browser's word that it is offline puts it off without one, and what was kept from an
    // earlier visit passes for today's (ADR 0094). That mode turns the reading again off when the line is back, so it
    // is asked for.
    queries: { retry: 1, refetchOnWindowFocus: false, networkMode: 'always', refetchOnReconnect: true },
  },
});

export function App() {
  useEffect(() => {
    // After a reload the access token is gone (it lives in memory only); the refresh cookie
    // brings a new one, or the user lands on the login page.
    if (sessionStore.getState().status === 'loading') {
      void sessionStore.renew();
    }
  }, []);

  return (
    <QueryClientProvider client={queryClient}>
      <RouterProvider router={router} />
      <Toaster />
    </QueryClientProvider>
  );
}
