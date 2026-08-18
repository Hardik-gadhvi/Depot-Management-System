import { UserRole } from '../models/user-role';

export interface NavItem {
  label: string;
  icon: string;
  route?: string;
  /** Empty means visible to every authenticated user. */
  roles?: readonly string[];
  /**
   * Listed but not built yet. Rendered inert rather than hidden so the shape of
   * the application stays visible, without a link that silently bounces the user
   * back to the dashboard.
   */
  comingSoon?: boolean;
  children?: NavItem[];
}

export interface NavSection {
  /** Omitted on the first group, which needs no heading. */
  label?: string;
  items: NavItem[];
}

/**
 * The sidebar, declared as data rather than markup.
 *
 * Keeping it here means role visibility is stated once per item instead of
 * being scattered across template conditionals — the "centralized authorization
 * approach" the shell needs, and the thing that makes adding a module a
 * one-line change.
 */
export const NAVIGATION: readonly NavSection[] = [
  {
    items: [
      { label: 'Dashboard', icon: 'space_dashboard', route: '/dashboard' }
    ]
  },
  {
    label: 'Procurement',
    items: [
      { label: 'Purchase Requests', icon: 'description', route: '/procurement/requests' },
      { label: 'Purchase Orders', icon: 'receipt_long', route: '/procurement/orders' },
      { label: 'Goods Receipts', icon: 'inventory', route: '/procurement/grn' }
    ]
  },
  {
    label: 'Inventory',
    items: [
      { label: 'Stock Overview', icon: 'inventory_2', route: '/inventory/stock' },
      { label: 'Stock Ledger', icon: 'account_tree', route: '/inventory/ledger' },
      { label: 'Issue Stock', icon: 'output', route: '/inventory/issue',
        roles: [UserRole.Admin, UserRole.DepotManager] },
      { label: 'Parts', icon: 'settings_input_component', route: '/inventory/parts' },
      { label: 'Categories', icon: 'category', route: '/inventory/categories' }
    ]
  },
  {
    label: 'Tyres',
    items: [
      { label: 'Tyre Inventory', icon: 'tire_repair', route: '/tyres' },
      { label: 'Installations', icon: 'build', route: '/tyres/installations' }
    ]
  },
  {
    label: 'Reports',
    items: [
      { label: 'Stock Report', icon: 'assessment', route: '/reports/stock' },
      { label: 'Procurement Report', icon: 'trending_up', route: '/reports/procurement' },
      { label: 'Low Stock', icon: 'warning', route: '/reports/low-stock' }
    ]
  },
  {
    label: 'Administration',
    items: [
      { label: 'Users', icon: 'group', route: '/admin/users', roles: [UserRole.Admin] },
      { label: 'Roles', icon: 'admin_panel_settings', route: '/admin/roles', roles: [UserRole.Admin] },
      {
        label: 'Divisions',
        icon: 'account_balance',
        route: '/admin/divisions',
        roles: [UserRole.Admin, UserRole.DivisionManager]
      },
      {
        label: 'Depots',
        icon: 'warehouse',
        route: '/admin/depots',
        roles: [UserRole.Admin, UserRole.DivisionManager]
      }
    ]
  }
];
