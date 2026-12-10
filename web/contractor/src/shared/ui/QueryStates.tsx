import { toProblem } from '@yalfan/shared/api/problem';
import { Button } from '@yalfan/shared/ui/Button';
import { errorMessage, t } from '../i18n/fa';

/** Grey bars where what is loading will be. */
export function Skeleton({ rows = 2 }: { rows?: number }) {
  return (
    <div className="flex flex-col gap-3 py-2" aria-busy>
      {Array.from({ length: rows }, (_, index) => (
        <div key={index} className="h-8 animate-pulse rounded bg-fill" />
      ))}
    </div>
  );
}

/** Why something did not load, and a way to try again on a weak mobile line. */
export function LoadError({ error, onRetry }: { error: unknown; onRetry: () => void }) {
  return (
    <div className="flex flex-col items-start gap-3 py-2">
      <p role="alert" className="text-danger">
        {errorMessage(toProblem(error).code)}
      </p>
      <Button variant="secondary" onClick={onRetry}>
        {t('home.retry')}
      </Button>
    </div>
  );
}
