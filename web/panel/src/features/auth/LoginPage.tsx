import { LoginForm, type LoginCalls } from '@yalfan/shared/auth/LoginForm';
import { Navigate, useLocation, useNavigate } from 'react-router';
import { SplashScreen } from '../../app/SplashScreen';
import { errorMessage, t } from '../../shared/i18n/fa';
import { developmentLoginCode, login, requestLoginCode } from './authApi';
import { useSession } from './useSession';

/** The panel's door (ADR 0046): the code is asked for and tried at /panel/auth. */
const calls: LoginCalls = {
  requestCode: requestLoginCode,
  login,
  // In a production build `import.meta.env.DEV` is false and the call is dropped from the bundle.
  developmentCode: import.meta.env.DEV ? developmentLoginCode : undefined,
};

/** The staff's login, the same two steps as the app's (ADR 0012, ADR 0049); then back where they were. */
export function LoginPage() {
  const session = useSession();
  const navigate = useNavigate();
  const location = useLocation();
  const from = (location.state as { from?: string } | null)?.from ?? '/';

  if (session.status === 'loading') {
    return <SplashScreen />;
  }

  if (session.status === 'signedIn') {
    return <Navigate to={from} replace />;
  }

  return (
    <LoginForm
      calls={calls}
      name={t('app.name')}
      subtitle={t('app.subtitle')}
      title={t('login.title')}
      codeSentTo={(mobile) => t('login.codeSentTo', { mobile })}
      errorMessage={errorMessage}
      // Nothing to wait for: a failed navigation is shown by the router's error page.
      onSignedIn={() => void navigate(from, { replace: true })}
    />
  );
}
