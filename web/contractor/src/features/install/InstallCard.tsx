import { buttonClass } from '@yalfan/shared/ui/buttonStyle';
import { Button } from '@yalfan/shared/ui/Button';
import { Card, CardHeader } from '@yalfan/shared/ui/Card';
import { useId, useState, useSyncExternalStore, type ReactNode } from 'react';
import { t } from '../../shared/i18n/fa';
import {
  browserStorage,
  chromeLink,
  dismissedRecently,
  installOffer,
  installWay,
  isInstalledApp,
  rememberDismissed,
} from './install';

/**
 * Offers to install the app on his phone (10.4g, ADR 0053), on the login and at the top of his home,
 * since the first time he opens the link he lands on the login. On Android Chrome's offer becomes
 * «نصب برنامه»; on an iPhone, which makes no offer, the Share menu's steps; in Samsung Internet a link that
 * opens the app in Chrome, since Play Protect blocks Samsung's install. Hidden on a computer, in the
 * installed app, while Chrome makes no offer, and for 7 days after «بعداً».
 *
 * On the login on purpose: an installed iPhone app keeps its own login, apart from Safari's, so
 * installing first saves him a second code. On Android Chrome makes its offer only after 30 seconds
 * and a touch, so there the card comes in under the form while he logs in, or on his home.
 */
export function InstallCard() {
  const offer = useSyncExternalStore(installOffer.subscribe, installOffer.get);
  const [dismissed, setDismissed] = useState(() => dismissedRecently(browserStorage(), Date.now()));
  const titleId = useId();
  const way = installWay(navigator.userAgent, navigator.maxTouchPoints);

  if (dismissed || way === null || isInstalledApp() || (way === 'android' && offer === null)) {
    return null;
  }

  function later() {
    rememberDismissed(browserStorage(), Date.now());
    setDismissed(true);
  }

  return (
    <Card labelledBy={titleId} gap={4}>
      <CardHeader id={titleId} title={t('install.title')} hint={t('install.hint')} />
      {way === 'apple' ? (
        <AppleSteps />
      ) : way === 'samsung' ? (
        <>
          <p className="text-sm leading-6 text-body">{t('install.samsung')}</p>
          <a
            href={chromeLink(window.location.host, window.location.protocol)}
            className={buttonClass('primary', 'w-full')}
          >
            {t('install.openInChrome')}
          </a>
        </>
      ) : (
        <Button className="w-full" onClick={() => void installOffer.install()}>
          {t('install.install')}
        </Button>
      )}
      <Button variant="secondary" className="w-full" onClick={later}>
        {t('install.later')}
      </Button>
    </Card>
  );
}

/**
 * The Share menu, step by step, each with the picture he looks for: Safari's, and since iOS 16.4
 * Chrome's and Firefox's on an iPhone add to the home screen the same way (ADR 0053 point 4).
 */
function AppleSteps() {
  return (
    <ol className="flex flex-col gap-3 text-sm leading-6 text-body">
      <Step picture={<ShareIcon />}>{t('install.appleShare')}</Step>
      <Step picture={<AddIcon />}>{t('install.appleAdd')}</Step>
      <Step picture={<img src="/apple-touch-icon.png" alt="" className="size-6 rounded-md" />}>
        {t('install.appleOpen')}
      </Step>
    </ol>
  );
}

function Step({ picture, children }: { picture: ReactNode; children: ReactNode }) {
  return (
    <li className="flex items-start gap-3">
      <span className="flex size-6 shrink-0 items-center justify-center text-ink" aria-hidden>
        {picture}
      </span>
      <span>{children}</span>
    </li>
  );
}

/** Safari's Share button: a box with an arrow up out of it. */
function ShareIcon() {
  return (
    <svg
      viewBox="0 0 24 24"
      className="size-6"
      fill="none"
      stroke="currentColor"
      strokeWidth={2}
      strokeLinecap="round"
      strokeLinejoin="round"
    >
      <path d="M12 3v12" />
      <path d="m8 7 4-4 4 4" />
      <path d="M8 10H6a2 2 0 0 0-2 2v7a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2v-7a2 2 0 0 0-2-2h-2" />
    </svg>
  );
}

/** The mark beside «Add to Home Screen» in the Share menu: a plus in a rounded square. */
function AddIcon() {
  return (
    <svg
      viewBox="0 0 24 24"
      className="size-6"
      fill="none"
      stroke="currentColor"
      strokeWidth={2}
      strokeLinecap="round"
      strokeLinejoin="round"
    >
      <rect x="3" y="3" width="18" height="18" rx="4" />
      <path d="M12 8v8M8 12h8" />
    </svg>
  );
}
