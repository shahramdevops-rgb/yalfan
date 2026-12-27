import { useEffect, useId, useRef } from 'react';
import { useQuery } from '@tanstack/react-query';
import { Button } from '@yalfan/shared/ui/Button';
import { Card, CardHeader } from '@yalfan/shared/ui/Card';
import { Notice } from '@yalfan/shared/ui/Notice';
import { refusalMessage } from '../../shared/api/refusal';
import { t } from '../../shared/i18n/fa';
import { helpGroups, helpTopics } from '../../shared/i18n/help.fa';
import { focusOnceDrawn } from '../../shared/ui/focusReturn';
import { SearchField } from '../../shared/ui/ListSearch';
import { useListAddress } from '../../shared/ui/listAddress';
import { PageHeader } from '../../shared/ui/PageHeader';
import { Answer } from './Answer';
import { answerKey, assistantApi, assistantKey } from './assistantApi';
import { findTopic, findTopics } from './help';
import { TopicLinks } from './TopicLinks';

/**
 * The how-to (task 3.5b, ADR 0091): every job by its question, under the part of the day's work it
 * belongs to, and a box that finds one by asking. For every staff role, and with nothing of the
 * workshop's records in it. What the box does not find is asked of the assistant (task 3.11,
 * ADR 0092), by its button alone: the search needs no Enter, so an Enter from habit must not send a
 * question out and pay for it. Without an assistant, or when it cannot be reached, the page is whole.
 */
export function HelpPage() {
  const { typed, setTyped } = useListAddress();
  const question = typed.trim();
  const found = findTopics(typed);

  const assistant = useQuery({ queryKey: assistantKey, queryFn: assistantApi.status });
  // Never on its own: an answer is asked for once, by the button, and kept while the panel is open.
  const answer = useQuery({
    queryKey: answerKey(question),
    queryFn: () => assistantApi.ask(question),
    enabled: false,
    retry: false,
    // With the line down it fails and says so; by default it would wait, silent, and go out when the line is back.
    networkMode: 'always',
    staleTime: Infinity,
    gcTime: Infinity,
  });
  const pieces = answer.data?.pieces.map(findTopic).filter((topic) => topic !== undefined);
  // Nothing that says a job is typed, so there is nothing to ask either.
  const canAsk = assistant.data?.isOn === true && found !== null && !answer.data;

  // The button goes once it is answered, and a keyboard would lose its place with it: the answer takes the focus, but
  // not from someone already typing the next question, and not on the way back from a piece.
  const result = useRef<HTMLDivElement>(null);
  const asked = useRef<string>(null);
  useEffect(() => {
    if (answer.data && asked.current === question) {
      asked.current = null;
      focusOnceDrawn(result);
    }
  }, [answer.data, question]);

  function ask() {
    asked.current = question;
    void answer.refetch();
  }

  return (
    <div className="flex max-w-3xl flex-col gap-6">
      <PageHeader title={t('help.title')} hint={t('help.hint')} />

      <SearchField label={t('help.search')} value={typed} onChange={setTyped} />

      {canAsk && (
        <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:gap-4">
          <Button variant="secondary" busy={answer.isFetching} onClick={ask}>
            {t('help.ask')}
          </Button>
          <p className="text-sm text-muted">{t('help.askHint')}</p>
        </div>
      )}

      {/* Always present, so a screen reader hears what was found, or that nothing was. */}
      <div ref={result} tabIndex={-1} aria-live="polite" className="flex flex-col gap-6 outline-none empty:hidden">
        {answer.isFetching && <p className="text-body">{t('help.asking')}</p>}
        {answer.error && !answer.isFetching && (
          <Notice tone="danger">{refusalMessage(answer.error, 'question')}</Notice>
        )}
        {pieces?.length === 0 && <p className="text-body">{t('help.unknown', { search: question })}</p>}
        {!pieces && found?.length === 0 && !answer.isFetching && !answer.error && (
          <p className="text-body">{t('help.notFound', { search: question })}</p>
        )}
        {pieces && pieces.length > 0 && <Answer sentence={answer.data?.answer} topics={pieces} />}
      </div>

      {pieces && pieces.length > 0 ? null : !pieces && found && found.length > 0 ? (
        <Card gap={4}>
          <CardHeader title={t('help.found')} />
          <TopicLinks topics={found} />
        </Card>
      ) : (
        // With nothing found, by the search or by the assistant, the whole list still stands under the sentence that
        // says so.
        helpGroups.map((group) => <Group key={group} group={group} />)
      )}
    </div>
  );
}

function Group({ group }: { group: (typeof helpGroups)[number] }) {
  const titleId = useId();
  return (
    <Card labelledBy={titleId} gap={4}>
      <CardHeader id={titleId} title={t(`help.group.${group}`)} />
      <TopicLinks topics={helpTopics.filter((topic) => topic.group === group)} />
    </Card>
  );
}
