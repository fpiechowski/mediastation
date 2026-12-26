# The self-tests that define stubs of helpers of MediaStation.Checks.psm1, and the names each one may define (story 7.37).
# tools/check-checks-module.ps1 and tools/check-run-entries.ps1 read this list: they do not count these names in these
# files as copies of the module, and every other tools/*.ps1 that defines a module name is still a problem. Each name
# here has to be defined in its file, so a stub that goes away also leaves the list. A key is the file name of a script in
# tools/; a script in tools/check-netflix-dpad/ would be keyed `check-netflix-dpad/<name>`, the label check-checks-module.ps1
# gives it (check-run-entries.ps1 reads only tools/*.ps1).
@{
    'check-browserhost-adopt.ps1' = @('Start-FetchInterceptor')
    'check-dpad-login-step.ps1'   = @('Note', 'Add-Jsonl', 'Save-Evidence')
    'check-dpad-title-steps.ps1'  = @('Note', 'Add-Jsonl', 'Get-RunEntries')
    'check-netflix-pause.ps1'     = @('Note', 'Add-Jsonl', 'Wait-For')
    'check-watch-keys-prompt.ps1' = @('Note', 'Add-Jsonl', 'Wait-For', 'Get-RunEntries', 'Send-Key', 'Save-Evidence')
}
