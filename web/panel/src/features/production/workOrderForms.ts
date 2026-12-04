import type { OneForm } from '../../shared/ui/useOneForm';

/** The forms a work order's page opens inside itself; a correction is named by its check. */
export type WorkOrderForm = 'move' | 'cancel' | 'credit' | `correct:${string}`;

/** The one of them open, shared by the page's parts (`useOneForm`). */
export type WorkOrderForms = OneForm<WorkOrderForm>;
