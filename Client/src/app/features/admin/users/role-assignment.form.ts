import { FormBuilder, FormControl, FormGroup, Validators } from '@angular/forms';

import { AssignRole, Role, RoleScope } from '../../../core/models/admin';

/**
 * The three controls every "grant a role" form needs, defined once so the create
 * page and the grant dialog cannot drift apart.
 *
 * `nonNullable` throughout: `getRawValue()` feeds an API call, and the default
 * `FormBuilder.group({ x: [''] })` types every control as `string | null`, which
 * makes the payload code apologise for a null that can never arrive.
 */
export type RoleAssignmentGroup = FormGroup<{
  roleId: FormControl<string>;
  divisionId: FormControl<string>;
  depotId: FormControl<string>;
}>;

export function createRoleAssignmentGroup(formBuilder: FormBuilder): RoleAssignmentGroup {
  return formBuilder.nonNullable.group({
    roleId: ['', Validators.required],
    divisionId: [''],
    depotId: ['']
  });
}

/**
 * Turns the form's value into the API payload.
 *
 * At most one id is sent. A depot already names its division, and the server
 * derives it — so sending both could only ever agree redundantly or disagree
 * and be rejected. Sending neither is right for an unscoped role.
 */
export function toAssignRole(value: {
  roleId: string;
  divisionId: string;
  depotId: string;
}): AssignRole {
  if (value.depotId) {
    return { roleId: value.roleId, depotId: value.depotId };
  }

  if (value.divisionId) {
    return { roleId: value.roleId, divisionId: value.divisionId };
  }

  return { roleId: value.roleId };
}

/**
 * Rewrites the scope validators for the role just chosen, and clears whatever
 * the previous role needed.
 *
 * This mirrors `Core.Authorization.RoleScopeRules`, which is the authority — the
 * scope arrives from the server on each role. The form only decides what to ask
 * for; the server still refuses a grant that does not fit.
 */
export function applyScopeRules(group: RoleAssignmentGroup, role: Role | undefined): void {
  const scope = role?.scope ?? null;

  const { divisionId, depotId } = group.controls;

  // A division is required in its own right only for a division-scoped role. For
  // a depot role the division select is a filter over the depot list and is
  // never submitted, so requiring it would block a form the server would accept.
  setRequired(divisionId, scope === RoleScope.Division);
  setRequired(depotId, scope === RoleScope.Depot);

  if (scope === RoleScope.Global) {
    divisionId.setValue('');
    depotId.setValue('');
  }

  if (scope === RoleScope.Division) {
    depotId.setValue('');
  }
}

/**
 * True when the field should be on screen at all for this role.
 *
 * Nothing is shown until a role is chosen: which scope is even meaningful is the
 * role's answer, and asking first would be asking a question with no context.
 * A role whose scope is null is a custom one the system has no opinion about, so
 * both fields are offered and neither is required.
 */
export function showsDivision(role: Role | undefined): boolean {
  return role !== undefined && role.scope !== RoleScope.Global;
}

export function showsDepot(role: Role | undefined): boolean {
  return role !== undefined && (role.scope === RoleScope.Depot || role.scope === null);
}

function setRequired(control: FormControl<string>, required: boolean): void {
  if (required) {
    control.addValidators(Validators.required);
  } else {
    control.removeValidators(Validators.required);
  }

  control.updateValueAndValidity({ emitEvent: false });
}
