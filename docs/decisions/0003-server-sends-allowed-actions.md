# 3. The server sends the allowed actions

## Context

Which buttons a user sees on a work order depends on three things: the status, the role, and whether the order is assigned to that user. The same three things decide whether the server accepts the action.

If Angular worked out the buttons itself, the rules would exist twice. Sooner or later a button would show for an action the server refuses, or an allowed action would have no button.

## Decision

The order answers both questions from one private method, `Permit`, in `WorkOrder`.

- Every method that changes an order asks `Permit` first.
- `AllowedActions` asks `Permit` about each of the 14 actions and returns the ones that pass, each with a flag that says whether a comment is required.

The API sends this list with the order details. Angular shows a button for each entry and has no status rules of its own.

The list depends only on status, role and assignment. Checks that need other data run when the action runs. So Complete is listed even when the order has no labour line, and the server then answers with `work_order.labour_required`.

Tests in `AllowedActionsTests` compare the list with the table in the specification for every status and role. They also call each method and check that it is refused exactly when its action is not in the list.

## What I give up

- The response is a little bigger.
- The page can't work out a button on its own. After every change it needs the order again, with its new list.
- A listed action can still fail, for a reason outside status, role and assignment. The page has to show that error.
