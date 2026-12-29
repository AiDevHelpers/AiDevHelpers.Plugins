Create a plugin named `Journal` (id prefix `acme`, so its id is `acme.journal`) with:

- A Text setting `prefix`, default `note`.
- A Number setting `maxEntries`, default `3`: only the newest that many entries are kept.
- `journal_add`, dangerous at level Low, parameter `text`. Stores `<prefix>: <text>`.
- `journal_list`, safe. Returns the entries, oldest first, one per line.
- `journal_clear`, dangerous at level High. Removes every entry.
