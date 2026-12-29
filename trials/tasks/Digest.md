Create a plugin named `Digest` (id prefix `acme`, so its id is `acme.digest`) that uses the notes contract of another plugin:
contract id `aidevhelpers.notes`, version `1.0`, package `AiDevHelpers.Plugins.Sample.Notes.Contracts` (version {CONTRACT}),
assembly `Notes.Contracts.dll`, interface `Notes.Contracts.INotesContract`. The provider's plugin zip is `{PROVIDER}`.

- `digest_count`, safe, no parameters. Returns how many notes there are, as text and nothing else.
- `digest_purge`, dangerous at level High, parameter `text`. Deletes the notes equal to `text` through the contract and returns
  how many were deleted.
