import { ibanLastFour } from '../../shared/format/iban';

/** The IBAN's last digits, which read left to right inside a Persian line. */
export function MaskedIban({ masked }: { masked: string }) {
  return (
    <span dir="ltr" className="whitespace-nowrap">
      {`•••• ${ibanLastFour(masked)}`}
    </span>
  );
}
