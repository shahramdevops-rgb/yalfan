import { NavLink } from 'react-router';

/**
 * A page's tabs, each a link with its own address, so a reload, a bookmark or the back button opens
 * the same tab: the catalog's lists (decided 1405/09/03) and the reports (ADR 0043 point 8). The tab
 * of the address is marked; the rest of the page is the caller's.
 */
export function TabLinks({ tabs, label }: { tabs: readonly { to: string; label: string }[]; label: string }) {
  return (
    <nav aria-label={label} className="flex gap-1 border-b border-line">
      {tabs.map((tab) => (
        <NavLink
          key={tab.to}
          to={tab.to}
          // Its own address alone: one tab's may begin with another's (`/money`, `/money/categories`).
          end
          className={({ isActive }) =>
            `-mb-px border-b-2 px-4 py-2.5 text-base transition-colors ${
              isActive ? 'border-brand font-medium text-brand-strong' : 'border-transparent text-body hover:text-ink'
            }`
          }
        >
          {tab.label}
        </NavLink>
      ))}
    </nav>
  );
}
