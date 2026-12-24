'use client';

import { usePathname, useRouter, useSearchParams } from 'next/navigation';
import { useEffect, useRef, useTransition, type SubmitEvent } from 'react';
import { longestSearch, searchText } from '../catalog/search';
import type { Locale } from '../i18n/locales';
import { links, searchKey } from './links';

export interface SearchProps {
  locale: Locale;
  /** The search's name, for its landmark, its field and its button, in the page's language. */
  label: string;
  /** In the empty field: what a bag can be looked for by. */
  hint: string;
}

/**
 * A search field of the header: the computer's, always open, and the phone's, in its sheet. What is
 * searched for lives in the address (ADR 0065), so the field follows it: Back, or the link that takes
 * the search off, changes what it shows. What the visitor is typing is never changed under his hands.
 *
 * Its form is the browser's own, sent to the list with its one field, so it works before the page's
 * scripts have come and without them; with them, the router opens the list in place.
 */
export function useSearchField({ locale, label, hint }: SearchProps, onSearch?: () => void) {
  const router = useRouter();
  const query = useSearchParams();
  const list = links.bags(locale);
  const searched = usePathname() === list ? searchText(query.get(searchKey) ?? '') : '';
  const [pending, startSearch] = useTransition();
  const field = useRef<HTMLInputElement>(null);
  /** The search the field was last made to show, or sent itself. */
  const shown = useRef(searched);

  useEffect(() => {
    if (field.current && shown.current !== searched) {
      field.current.value = searched;
    }
    shown.current = searched;
  }, [searched]);

  const submit = (event: SubmitEvent<HTMLFormElement>) => {
    event.preventDefault();
    const search = searchText(field.current?.value ?? '');
    // Nothing to look for: the visitor stays where he is, unless there is a search to take off.
    if (!search && !searched) {
      field.current?.focus();
      return;
    }
    shown.current = search;
    onSearch?.();
    startSearch(() => router.push(links.bags(locale, { search })));
  };

  return {
    /** A new search looks among every bag: the group, prints and colours chosen before it are not sent. */
    form: { role: 'search', 'aria-label': label, 'aria-busy': pending, action: list, onSubmit: submit },
    field: {
      ref: field,
      type: 'search',
      name: searchKey,
      defaultValue: searched,
      'aria-label': label,
      placeholder: hint,
      maxLength: longestSearch,
      autoComplete: 'off',
      // A bag's name is in no dictionary, and would be underlined in red.
      spellCheck: false,
      enterKeyHint: 'search',
    },
    /** The list is on its way. */
    pending,
    /** Puts the focus in the field, what it holds marked, so typing replaces it. */
    focus: () => {
      field.current?.focus();
      field.current?.select();
    },
  } as const;
}
