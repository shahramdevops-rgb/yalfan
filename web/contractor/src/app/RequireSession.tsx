import { Navigate, Outlet } from 'react-router';
import { useSession } from '../features/auth/useSession';
import { SplashScreen } from './SplashScreen';

/** Every page behind it needs a session; without one the contractor goes to the login page. */
export function RequireSession() {
  const session = useSession();

  if (session.status === 'loading') {
    return <SplashScreen />;
  }

  if (session.status === 'signedOut') {
    return <Navigate to="/login" replace />;
  }

  return <Outlet />;
}
