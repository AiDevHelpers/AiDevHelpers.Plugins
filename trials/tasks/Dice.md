Create a plugin named `Dice` (id prefix `acme`, so its id is `acme.dice`) with one tool:

- `dice_roll`, safe, parameter `sides` (integer). Returns a random whole number from 1 to `sides`, as text and nothing else.
  Fewer than 2 sides is a tool error.
