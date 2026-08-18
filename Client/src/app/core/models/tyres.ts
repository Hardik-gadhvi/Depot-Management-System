import { PageRequest } from './paged-response';

/**
 * Mirrors `Core.Enums.TyreStatus`.
 *
 * These numbers are persisted, so they must stay in lockstep with the C# enum —
 * the backend has a unit test pinning them for exactly this reason.
 */
export enum TyreStatus {
  InStock = 1,
  Fitted = 2,
  Scrapped = 3
}

export interface Tyre {
  id: string;
  tyreNumber: string;
  size: string;
  category: string;
  /** ISO date. Informational — a tyre out of warranty is still usable. */
  warrantyTill: string;
  depotId: string;
  depotName: string;
  statusId: TyreStatus;
  statusName: string;
  /** The vehicle it is on, when it is on one. */
  fittedTo: string | null;
  fittedPosition: string | null;
}

export interface TyreInstallation {
  id: string;
  tyreId: string;
  tyreNumber: string;
  vehicleRegistration: string;
  position: string;
  installedAt: string;
  /** Null while the tyre is still on the vehicle. */
  removedAt: string | null;
  replacedTyreId: string | null;
  replacedTyreNumber: string | null;
}

export interface TyreDetail extends Tyre {
  /** Newest first. */
  history: TyreInstallation[];
}

export interface TyreQuery extends PageRequest {
  depotId?: string;
  status?: TyreStatus;
  warrantyExpired?: boolean;
}

export interface TyreInstallationQuery extends PageRequest {
  depotId?: string;
  tyreId?: string;
  vehicleRegistration?: string;
  /** True for tyres on the road now, false for past fittings. */
  current?: boolean;
}

export interface CreateTyre {
  tyreNumber: string;
  size: string;
  category: string;
  warrantyTill: string;
  depotId: string;
}

export interface FitTyre {
  vehicleRegistration: string;
  position: string;
  installedAt?: string;
}

export interface RemoveTyre {
  removedAt?: string;
  /** When true the tyre is scrapped rather than returned to stock. */
  scrap: boolean;
}

/**
 * Maps a tyre status onto the design system's badge modifier, so status colour
 * is decided in exactly one place — the same approach the purchase request
 * status uses.
 */
export function tyreStatusTone(
  status: TyreStatus
): 'neutral' | 'warning' | 'success' | 'error' | 'info' {
  switch (status) {
    case TyreStatus.InStock:
      return 'success';
    case TyreStatus.Fitted:
      return 'info';
    case TyreStatus.Scrapped:
      return 'neutral';
    default:
      return 'neutral';
  }
}

/** A warranty already spent. Worth flagging, never a reason to refuse anything. */
export function isWarrantyExpired(tyre: Tyre, asAt = new Date()): boolean {
  return new Date(tyre.warrantyTill) < asAt;
}
