// AD-13, DW-207: the targets of `actionResult` that this bundle knows, in the order of `PageActionTarget` in Core.
// A driver hotfix cannot add a target: Core reads a closed list. A driver returns `other` for a target that is not here.
// The type checks that the list has every target of the generated contract; the test `Page_bundle_action_targets_match_the_core_list` checks the order and the names against Core.
import type { PageActionResult } from '../../contracts/generated/page-action-result';

export const ACTION_TARGETS = {
  none: true,
  ring: true,
  card: true,
  header: true,
  field: true,
  modalAction: true,
  modalContent: true,
  tile: true,
  screenAction: true,
  player: true,
  prompt: true,
  overlay: true,
  panel: true,
  other: true,
} as const satisfies Record<PageActionResult['target'], true>;
