import { LoginForm, type LoginCalls } from '@yalfan/shared/auth/LoginForm';
import { Navigate, useNavigate } from 'react-router';
import { SplashScreen } from '../../app/SplashScreen';
import { errorMessage, t } from '../../shared/i18n/fa';
import { InstallCard } from '../install/InstallCard';
import { developmentLoginCode, login, requestLoginCode } from './authApi';
import { useSession } from './useSession';

/** The app's door (ADR 0046): the code is asked for and tried at /app/auth. */
const calls: LoginCalls = {
  requestCode: requestLoginCode,
  login,
  // In a production build `import.meta.env.DEV` is false and the call is dropped from the bundle.
  developmentCode: import.meta.env.DEV ? developmentLoginCode : undefined,
};

/**
 * The contractor's login, the same two steps as the panel's (ADR 0012, ADR 0049); then his home. Under
 * it, the offer to install the app (10.4g).
 */
export function LoginPage() {
  const session = useSession();
  const navigate = useNavigate();

  if (session.status === 'loading') {
    return <SplashScreen />;
  }

  if (session.status === 'signedIn') {
    return <Navigate to="/" replace />;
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
      onSignedIn={() => void navigate('/', { replace: true })}
      // The first time he opens the link he lands here; on an iPhone, installing before logging in
      // saves him a second code (ADR 0053).
      after={<InstallCard />}
    />
  );
}
