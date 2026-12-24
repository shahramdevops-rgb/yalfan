import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useId, useRef, useState, type FormEvent, type KeyboardEvent, type RefObject } from 'react';
import { toProblem } from '@yalfan/shared/api/problem';
import { Button } from '@yalfan/shared/ui/Button';
import { Notice } from '@yalfan/shared/ui/Notice';
import { TextField } from '@yalfan/shared/ui/TextField';
import { refusalMessage } from '../../shared/api/refusal';
import type { Write } from '../../shared/api/serialWrites';
import { t } from '../../shared/i18n/fa';
import { InsetForm } from '../../shared/ui/Form';
import { TextAreaField } from '../../shared/ui/TextAreaField';
import { productsApi, sizeOffersKey, type ProductDetails } from './productsApi';
import {
  isPartly,
  languageNames,
  languages,
  offeredFor,
  refusedTexts,
  sameTexts,
  savedTexts,
  writtenIn,
  type Language,
  type TextErrors,
} from './translations';

interface StoreTranslationsProps {
  product: ProductDetails;
  write: Write<ProductDetails>;
}

/**
 * The model's texts on the store's Arabic and English pages (task 11.5c, ADR 0084): a line for each language,
 * opened by a tap as the price is, its name, description and sizes typed together by whoever knows it.
 */
export function StoreTranslations({ product, write }: StoreTranslationsProps) {
  const labelId = useId();

  return (
    <div role="group" aria-labelledby={labelId} className="flex flex-col gap-2 sm:flex-row">
      <span id={labelId} className="shrink-0 pt-1 text-sm text-muted sm:w-20">
        {t('translations.label')}
      </span>
      <div className="flex min-w-0 flex-1 flex-col gap-2">
        {languages.map((language) => (
          <LanguageLine key={language} product={product} write={write} language={language} />
        ))}
      </div>
    </div>
  );
}

interface LanguageLineProps extends StoreTranslationsProps {
  language: Language;
}

function LanguageLine({ product, write, language }: LanguageLineProps) {
  const [open, setOpen] = useState(false);
  const line = useRef<HTMLButtonElement>(null);
  const name = product.translations[language]?.name;
  const change = t('translations.change', { name: product.name, language: t(languageNames[language]) });

  return (
    <div className="flex flex-col gap-3">
      <button
        ref={line}
        type="button"
        onClick={() => setOpen(true)}
        title={change}
        aria-expanded={open}
        className="-my-0.5 -ms-2 flex flex-wrap gap-x-3 self-start rounded-md px-2 py-1 text-start hover:bg-fill focus-visible:outline-2 focus-visible:outline-brand sm:ms-0"
      >
        <span className="font-medium text-ink">{t(languageNames[language])}</span>
        {name ? (
          <>
            <span className="text-ink" {...writtenIn(language)}>
              {name}
            </span>
            {isPartly(product, language) && <span className="text-muted">{t('translations.partly')}</span>}
          </>
        ) : (
          <span className="text-muted">{t('translations.none')}</span>
        )}
        <span className="sr-only">{change}</span>
      </button>

      {open && (
        <TextsForm product={product} write={write} language={language} line={line} onClose={() => setOpen(false)} />
      )}
    </div>
  );
}

interface TextsFormProps extends LanguageLineProps {
  /** The line that opened it, which gets the focus back when the form closes. */
  line: RefObject<HTMLButtonElement | null>;
  onClose: () => void;
}

/** Every text of one language, each with its Persian beside it; one emptied is taken off. */
function TextsForm({ product, write, language, line, onClose }: TextsFormProps) {
  const queryClient = useQueryClient();
  const headingId = useId();
  const saved = savedTexts(product, language);
  const [name, setName] = useState(saved.name);
  const [description, setDescription] = useState(saved.description);
  // Only the sizes typed here: another shows what it has, or what the last model called it.
  const [typedSizes, setTypedSizes] = useState<Record<string, string>>({});
  const [errors, setErrors] = useState<TextErrors>({});
  const [refused, setRefused] = useState<string>();
  const [busy, setBusy] = useState(false);

  const offers = useQuery({
    queryKey: sizeOffersKey(language),
    queryFn: () => productsApi.sizeOffers(language),
    enabled: product.sizes.some((size) => size.translations[language] === null),
  });
  const sizes = product.sizes.map((size) => {
    const offered = offeredFor(size, language, offers.data);
    const typed = typedSizes[size.id];
    return {
      size,
      text: typed ?? offered ?? saved.sizes[size.id] ?? '',
      isOffered: typed === undefined && offered !== undefined,
    };
  });

  const clear = (box: string) => setErrors((before) => ({ ...before, [box]: undefined }));

  async function save(event: FormEvent) {
    event.preventDefault();
    setRefused(undefined);
    setErrors({});

    const typed = { name, description, sizes: Object.fromEntries(sizes.map(({ size, text }) => [size.id, text])) };
    if (sameTexts(typed, saved)) {
      onClose();
      return;
    }

    setBusy(true);
    try {
      await write(() =>
        productsApi.translate(product.id, language, {
          name,
          description,
          sizes: sizes.map(({ size, text }) => ({ id: size.id, name: text })),
        }),
      );
      void queryClient.invalidateQueries({ queryKey: sizeOffersKey(language) });
      onClose();
    } catch (error) {
      setBusy(false);
      const boxes = refusedTexts(
        toProblem(error),
        sizes.map(({ size }) => size.id),
      );
      setErrors(boxes);
      if (Object.keys(boxes).length === 0) {
        setRefused(refusalMessage(error));
      }
    }
  }

  function onKeyDown(event: KeyboardEvent<HTMLFormElement>) {
    if (event.key === 'Escape' && !busy) {
      event.preventDefault();
      onClose();
    }
  }

  return (
    <InsetForm labelledBy={headingId} onSubmit={save} onKeyDown={onKeyDown} returnFocus={line}>
      <h3 id={headingId} className="font-bold">
        {t('translations.form.title', { name: product.name, language: t(languageNames[language]) })}
      </h3>
      <p className="-mt-2 text-sm text-muted">
        {t('translations.form.hint', { language: t(languageNames[language]) })}
      </p>

      <TextField
        label={t('translations.form.name', { name: product.name })}
        autoComplete="off"
        autoFocus
        maxLength={nameMaxLength}
        value={name}
        onChange={(event) => {
          setName(event.target.value);
          clear('name');
        }}
        error={errors['name']}
        disabled={busy}
        className="w-full max-w-md"
        {...writtenIn(language)}
      />

      <TextAreaField
        label={
          product.description
            ? t('translations.form.description', { text: product.description })
            : t('translations.form.newDescription')
        }
        maxLength={descriptionMaxLength}
        value={description}
        onChange={(event) => {
          setDescription(event.target.value);
          clear('description');
        }}
        error={errors['description']}
        disabled={busy}
        {...writtenIn(language)}
      />

      {sizes.length > 0 && (
        <div className="grid items-start gap-3 sm:grid-cols-2">
          {sizes.map(({ size, text, isOffered }) => (
            <TextField
              key={size.id}
              label={t('translations.form.size', { name: size.name })}
              hint={isOffered ? t('translations.form.offered') : undefined}
              autoComplete="off"
              maxLength={sizeMaxLength}
              value={text}
              onChange={(event) => {
                const typed = event.target.value;
                setTypedSizes((before) => ({ ...before, [size.id]: typed }));
                clear(size.id);
              }}
              error={errors[size.id]}
              disabled={busy}
              className="w-full"
              {...writtenIn(language)}
            />
          ))}
        </div>
      )}

      {refused && <Notice tone="danger">{refused}</Notice>}

      <div className="flex flex-wrap gap-3">
        <Button type="submit" busy={busy}>
          {t('translations.form.save')}
        </Button>
        <Button variant="secondary" onClick={onClose} disabled={busy}>
          {t('translations.form.cancel')}
        </Button>
      </div>
    </InsetForm>
  );
}

/** The longest texts the API takes (Product.NameMaxLength, DescriptionMaxLength, ProductSize.NameMaxLength). */
const nameMaxLength = 100;
const descriptionMaxLength = 1000;
const sizeMaxLength = 30;
