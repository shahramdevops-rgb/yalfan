'use client';

import { unstable_isUnrecognizedActionError as isUnrecognizedActionError, unstable_rethrow } from 'next/navigation';
import { useActionState, useEffect, useRef, useState, useTransition, type FormEvent, type ReactNode } from 'react';
import { fill } from '../i18n/numbers';
import type { orderWords } from '../i18n/order';
import { placeOrder } from './actions';
import { deliveryMethods, firstAnswer, type OrderAnswer, type OrderField } from './answer';
import { Field } from './Field';
import { Sending } from './sending';

type Words = typeof orderWords;

interface OrderFormProps {
  words: Words;
  /** A new form's own key, made as the page is drawn. */
  formKey: string;
  /** What the post costs for these bags, in words, or that it is free. */
  postCost: string;
  /** The page's heading, by its id, focused when the form is gone: his login was over. */
  then: string;
  /** The label with the total and the button, drawn on the server (OrderTotal.tsx). */
  children: ReactNode;
}

/**
 * All an order asks (task 12.2, ADR 0100), on one page: for whom, where to and by what. One form, sent whole: with no script the
 * browser sends it and the page comes back with what was typed (`useActionState`); with one the page stays, and only what is
 * wrong is said, each in its place. What a tick opens, and the total with it, follows by CSS alone (globals.css,
 * `for-other`, `as-gift`, `on-receipt`), so it works in both.
 */
export function OrderForm({ words, formKey, postCost, then, children }: OrderFormProps) {
  const [posted, post] = useActionState(placeOrder, firstAnswer);
  const [answer, setAnswer] = useState<OrderAnswer>(posted);
  // The first one stays while the page is drawn again, so the same form sent again is the same order.
  const [key] = useState(posted.typed.formKey || formKey);
  const [sending, start] = useTransition();
  const form = useRef<HTMLFormElement>(null);
  const { typed } = posted;

  // After an answer the first field that is wrong has the focus, and on a phone it is then in sight.
  const answered = useRef(answer);
  useEffect(() => {
    if (answered.current !== answer) {
      answered.current = answer;
      form.current?.querySelector<HTMLElement>('[aria-invalid]')?.focus();
    }
  }, [answer]);

  function send(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    // Pressed again before the answer.
    if (sending) {
      return;
    }
    const sent = new FormData(event.currentTarget);
    start(async () => {
      try {
        const next = await placeOrder(answer, sent);
        start(() => setAnswer(next));
        if (next.error === null && Object.keys(next.faults).length === 0) {
          document.getElementById(then)?.focus({ preventScroll: true });
        }
      } catch (error) {
        // The order's own page, or the cart, is on its way.
        unstable_rethrow(error);
        if (isUnrecognizedActionError(error)) {
          window.location.reload();
        } else {
          start(() => setAnswer({ ...answer, faults: {}, error: 'failed' }));
        }
      }
    });
  }

  const fault = (field: OrderField) => {
    const kind = answer.faults[field];
    if (!kind) {
      return undefined;
    }
    const said = kind === 'tooLong' ? {} : (words[kind] as Partial<Record<OrderField, string>>);
    return said[field] ?? words.tooLong;
  };

  return (
    <form
      ref={form}
      action={post}
      onSubmit={send}
      noValidate
      className="grid items-start gap-x-[clamp(2rem,4.5vw,5rem)] gap-y-10 wide:grid-cols-[minmax(0,1.6fr)_minmax(19rem,1fr)]"
    >
      <input type="hidden" name="formKey" value={key} />
      <div className="grid gap-9">
        <Part name={words.who}>
          <Field
            name="buyerName"
            label={words.buyerName}
            autoComplete="name"
            maxLength={100}
            defaultValue={typed.buyerName}
            fault={fault('buyerName')}
          />
          <div className="grid gap-4">
            <Tick name="forSomeoneElse" label={words.someoneElse} ticked={typed.forSomeoneElse} />
            <div className="hidden gap-4 border-s border-gold ps-5 for-other:grid">
              <Field
                name="receiverName"
                label={words.receiverName}
                autoComplete="off"
                maxLength={100}
                defaultValue={typed.receiverName}
                fault={fault('receiverName')}
              />
              <Field
                name="receiverMobile"
                label={words.receiverMobile}
                hint={words.receiverHint}
                type="tel"
                dir="ltr"
                spellCheck={false}
                autoComplete="off"
                maxLength={20}
                defaultValue={typed.receiverMobile}
                fault={fault('receiverMobile')}
              />
            </div>
            <Tick name="isGift" label={words.gift} hint={words.giftHint} ticked={typed.isGift} />
            <div className="hidden border-s border-gold ps-5 as-gift:block">
              <Field
                name="giftMessage"
                label={words.giftMessage}
                optional={words.optional}
                lines={3}
                maxLength={300}
                defaultValue={typed.giftMessage}
                fault={fault('giftMessage')}
              />
            </div>
          </div>
        </Part>
        <Part name={words.where}>
          <div className="grid grid-cols-2 gap-x-4 gap-y-5 wide:grid-cols-4">
            <Field
              name="city"
              label={words.city}
              autoComplete="address-level2"
              maxLength={50}
              defaultValue={typed.city}
              fault={fault('city')}
              place="col-span-full wide:col-span-2"
            />
            <Field
              name="address"
              label={words.address}
              lines={2}
              autoComplete="street-address"
              maxLength={300}
              defaultValue={typed.address}
              fault={fault('address')}
              place="col-span-full"
            />
            <Field
              name="houseNumber"
              label={words.houseNumber}
              autoComplete="off"
              maxLength={20}
              defaultValue={typed.houseNumber}
              fault={fault('houseNumber')}
            />
            <Field
              name="unit"
              label={words.unit}
              optional={words.optional}
              autoComplete="off"
              maxLength={20}
              defaultValue={typed.unit}
              fault={fault('unit')}
            />
            <Field
              name="postalCode"
              label={words.postalCode}
              optional={words.optional}
              dir="ltr"
              inputMode="numeric"
              spellCheck={false}
              autoComplete="postal-code"
              maxLength={20}
              defaultValue={typed.postalCode}
              fault={fault('postalCode')}
              place="col-span-full wide:col-span-2"
            />
          </div>
        </Part>
        <Part name={words.how}>
          <p className="hidden text-pretty text-ink-soft as-gift:block">{fill(words.giftByPost, { cost: postCost })}</p>
          <fieldset className="-my-3 grid as-gift:hidden">
            <legend className="sr-only">{words.how}</legend>
            {deliveryMethods.map((method) => (
              <label
                key={method}
                className="flex min-h-13 cursor-pointer items-center gap-3 border-b border-hair last:border-b-0"
              >
                <input
                  type="radio"
                  name="method"
                  value={method}
                  defaultChecked={typed.method === method}
                  className="size-5 flex-none cursor-pointer accent-accent"
                />
                <span className="font-medium">{words.methods[method]}</span>
                <span className="ms-auto text-end text-sm text-ink-soft">
                  {method === 'post' ? postCost : words.onReceipt}
                </span>
              </label>
            ))}
          </fieldset>
        </Part>
      </div>
      <Sending value={{ sending, message: answer.error && words.errors[answer.error] }}>{children}</Sending>
    </form>
  );
}

/** A part of the form under its hairline, as the text pages' are. */
function Part({ name, children }: { name: string; children: ReactNode }) {
  return (
    <section className="grid gap-5 border-t border-hair-strong pt-6">
      <h2 className="text-lg font-semibold">{name}</h2>
      {children}
    </section>
  );
}

function Tick({ name, label, hint, ticked }: { name: string; label: string; hint?: string; ticked: boolean }) {
  return (
    <label className="flex cursor-pointer items-start gap-3 py-1.5">
      <input
        type="checkbox"
        name={name}
        defaultChecked={ticked}
        aria-describedby={hint && `${name}-hint`}
        className="mt-[0.2rem] size-5 flex-none cursor-pointer accent-accent"
      />
      <span className="grid gap-0.5">
        <span className="font-medium">{label}</span>
        {hint && (
          <span id={`${name}-hint`} className="text-sm text-pretty text-ink-soft">
            {hint}
          </span>
        )}
      </span>
    </label>
  );
}
