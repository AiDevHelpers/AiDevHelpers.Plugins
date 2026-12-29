# AI author trial

A fresh headless agent gets the README and a local feed, and writes one plugin per task. The acceptance smoke projects here are
never copied into its folder.

```powershell
pwsh trials/run-trial.ps1 -Sample <AiDevHelpers.Plugins.Sample checkout> -Work <empty folder outside any repo>
```

`-Task Dice,Journal,Digest` picks tasks; `-CheckOnly` checks the folders of an earlier run.
