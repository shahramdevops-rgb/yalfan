import { toPersianDigits } from './digits';

// What both apps show of an IBAN (شبا) they did not type: the API sends it masked, with only its last
// four digits (ADR 0019), and a transfer says it went to «شبای •••• ۱۲۳۴» (ADR 0039). Moved from the
// panel for the contractor's account (task 10.4e); typing an IBAN stays the panel's.

/** The last four digits of the masked IBAN the API sends ("IR** **** … **12 34"), in Persian: "۱۲۳۴". */
export function ibanLastFour(masked: string): string {
  return toPersianDigits(masked.replace(/\D/g, '').slice(-4));
}
