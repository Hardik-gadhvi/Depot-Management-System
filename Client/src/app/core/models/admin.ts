import { PageRequest } from './paged-response';

/**
 * Mirrors `Core.Authorization.RoleScope`.
 *
 * The values are not persisted anywhere — they travel on `/api/roles` only — but
 * the meaning is the domain's, not the UI's. Which of division and depot a form
 * must ask for is decided by this, so the rule lives in one place and the client
 * reads it rather than restating it.
 */
export enum RoleScope {
  Global = 0,
  Division = 1,
  Depot = 2
}

export interface Role {
  id: string;
  name: string;
  /** Null for roles the system has no opinion about; they take any scope. */
  scope: RoleScope | null;
}

export interface UserListItem {
  id: string;
  userName: string;
  email: string;
  isActive: boolean;
  createdAt: string;
  /** Distinct role names. Empty means the account cannot sign in. */
  roles: string[];
}

/** One grant: a role and the part of the organisation it applies to. */
export interface UserAssignment {
  id: string;
  roleId: string;
  roleName: string;
  divisionId: string | null;
  divisionName: string | null;
  depotId: string | null;
  depotName: string | null;
}

export interface UserDetail {
  id: string;
  userName: string;
  email: string;
  isActive: boolean;
  createdAt: string;
  assignments: UserAssignment[];
}

export interface UserQuery extends PageRequest {
  roleId?: string;
  divisionId?: string;
  depotId?: string;
  /** Unset lists both, which is what an administrator usually wants. */
  isActive?: boolean;
}

/**
 * A requested grant.
 *
 * At most one of `divisionId` and `depotId` is ever sent: the server derives a
 * depot's division from the depot itself, so sending both risks stating a
 * contradiction the server would have to reject.
 */
export interface AssignRole {
  roleId: string;
  divisionId?: string;
  depotId?: string;
}

export interface CreateUser {
  userName: string;
  email: string;
  password: string;
  /** Required. An account without a role cannot sign in. */
  assignment: AssignRole;
}

/** Mirrors `Application.DTOs.CreateRoleDto`. */
export interface CreateRole {
  name: string;
}

export const ROLE_NAME_MAX_LENGTH = 50;

/**
 * A role the system has an opinion about.
 *
 * `RoleScopeRules.ScopeOf` returns a scope for exactly the three roles that
 * authorization attributes name, and null for every other. So a null scope is
 * the server saying "this one is yours, not mine" — the client reads that answer
 * rather than keeping its own list of which roles are built in.
 */
export function isBuiltInRole(role: Role): boolean {
  return role.scope !== null;
}

/** How far a role's authority reaches, in words. */
export function roleScopeLabel(role: Role): string {
  switch (role.scope) {
    case RoleScope.Global:
      return 'Whole organisation';
    case RoleScope.Division:
      return 'One division';
    case RoleScope.Depot:
      return 'One depot';
    default:
      return 'Any scope';
  }
}

/**
 * Mirrors `Application.DTOs.CreateDivisionDto`. The code is uppercased by the
 * server, so what is typed here need not be.
 */
export interface CreateDivision {
  code: string;
  name: string;
}

/** Mirrors `Application.DTOs.CreateDepotDto`. */
export interface CreateDepot {
  code: string;
  name: string;
  divisionId: string;
}

/**
 * The shape rules the server applies to a division or depot code, restated so a
 * mistake is caught before a round trip rather than after one.
 */
export const ORGANIZATION_CODE_PATTERN = /^[A-Za-z0-9-]+$/;
export const ORGANIZATION_CODE_MAX_LENGTH = 20;
export const ORGANIZATION_NAME_MAX_LENGTH = 100;

/** The scope label shown against a grant, or null when the role is unscoped. */
export function assignmentScopeLabel(assignment: UserAssignment): string | null {
  if (assignment.depotName) {
    return assignment.divisionName
      ? `${assignment.depotName} · ${assignment.divisionName}`
      : assignment.depotName;
  }

  return assignment.divisionName;
}
