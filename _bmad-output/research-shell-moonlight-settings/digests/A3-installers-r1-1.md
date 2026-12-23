# Digest A3 round 1: Windows installers (web, accessed 2026-12-23)

## Candidate screen

Budget used: 12 pages opened (the cap) and 24 tool calls. Three finalists survive; the screen for two candidates (Squirrel, Advanced Installer) rests on missing evidence, not on a proven gate failure.

| Candidate | Verdict | Gate and reason |
|---|---|---|
| Inno Setup 7 | **Kept** | Wizard, non-administrative installs, scripting and signing are documented (F3). Non-commercial users are not asked to buy a licence (F2). |
| NSIS 3 | **Kept** | Wizard UI, scripting and plug-ins, "completely free for any use" (F9). Per-user mode (G2) and signing (G6) were not evidenced in the pages read. |
| WiX Toolset 7 (MSI + Burn) | **Kept, with a G3 risk and a G5 condition** | G3: Windows Installer is designed to reinstall missing or replaced components (F15). G5: binaries require adherence to the OSMF EULA, with a US$10,000 revenue threshold (F5, F6). |
| Velopack | **Cut: G1, and G2/G3 on layout** | `Setup.exe` is "one-click" and "will not show any questions / wizards to the user" (F11). It installs its own tree (`%LocalAppData%\{packId}`, `current`, `Update.exe`), not sibling version folders (F11). A wizard exists only through its MSI output, which brings MSI semantics (F12, F15). |
| MSIX + App Installer | **Cut: G3 and G2** | Package files are read-only under `C:\Program Files\WindowsApps\…`, and Windows blocks launch if they are tampered with (F13). The product's updater cannot change the install location. |
| Squirrel.Windows / Clowd.Squirrel | **Cut: not evidenced from a page I opened** | A search summary of the Clowd.Squirrel README says the project moved to Velopack and the upstream is in disrepair (Leads). Treat as unverified. |
| Advanced Installer | **Not screened** | The price page returned HTTP 403 to my fetch tool, so G5 and cost could not be read directly. This is not a proven gate failure. |
| Wildcard: WixSharp | **Not established** | Seen in search results only (Leads). It builds MSI packages, so F15 would apply (inference). |

## Findings

1. Inno Setup's current stable release is 7.1.1, dated October 28, 2026; a 7.2.0-preview-1 is dated November 23, 2026, and the 6.x line is still served as 6.7.4, also October 28, 2026. I have one source only for this version claim.
   `source: https://jrsoftware.org/isdl.php | publisher: jrsoftware.org (Jordan Russell) | pub_date: 2026-11 | accessed: 2026-12-23 | confidence: medium | class: version`

2. **[load-bearing]** Inno Setup asks commercial users to buy a licence but says purchase is "not strictly required"; commercial means a for-profit organisation, or an individual doing for-profit work, with annual revenue above USD 5000. Non-commercial users are not asked to buy, but "monetary donations received … for open-source/freeware software do count" toward the threshold. Licences are perpetual with two years of updates in three tiers (Single User, Team 2–5, Enterprise); the fetched page showed no price amounts.
   `source: https://jrsoftware.org/isorder.php | publisher: jrsoftware.org (Jordan Russell) | pub_date: unknown | accessed: 2026-12-23 | confidence: high | class: licence`

3. **[load-bearing]** Inno Setup's feature page lists "Extensive support for both administrative and non administrative installations" and a "Resizable standard Windows wizard interface". For custom steps it lists an "Integrated Pascal scripting engine option for advanced run-time install and uninstall customization" and "Running other programs before, during, or after install". It also lists multilingual installs, "Silent install and silent uninstall", "Complete uninstall capabilities" and "Support for digitally signed installs and uninstalls"; the source is on GitHub and the page says "There are some restrictions on distribution and use".
   `source: https://jrsoftware.org/isinfo.php | publisher: jrsoftware.org (Jordan Russell) | pub_date: unknown | accessed: 2026-12-23 | confidence: high | class: behaviour`

4. WiX Toolset's latest release is v7.0.1 (26 Oct 2026), after v7.0.0 (6 Apr 2026), release candidates on 6 Feb and 5 Mar 2026, and v6.0.2 (28 Aug 2025). The fetch tool took the years from the linked blog posts because the listing omits them; I have one source for v7.0.1.
   `source: https://github.com/wixtoolset/wix/releases | publisher: WiX Toolset project (GitHub) | pub_date: 2026-10-26 | accessed: 2026-12-23 | confidence: medium | class: version`

5. The v7.x release notes say "The source code is freely available under the terms of the LICENSE" and "Use of this binary release requires adherence to the OSMF EULA." The v6.0.2 notes used stricter wording: "if you use this project to generate revenue, the Open Source Maintenance Fee is required", including for "downloading releases". The page states no fee amount.
   `source: https://github.com/wixtoolset/wix/releases | publisher: WiX Toolset project (GitHub) | pub_date: 2026-10-26 | accessed: 2026-12-23 | confidence: high | class: licence`

6. **[load-bearing]** WiX v7 adopts Open Source Maintenance Fee v1.1, which adds a "minimum annual revenue threshold of US$10,000 before the maintenance fee applies"; "if you're more tinkering than selling, you can use WiX without the fee". Because .NET cannot force EULA acceptance for command-line tools, v7 adds ways for users to acknowledge the OSMF EULA; the exact switch was not read, and it matters for an unattended build (G4). This source is older than the 3-month bar for licence terms.
   `source: https://www.firegiant.com/blog/2026/2/6/wix-v700-rc1-is-here/ | publisher: FireGiant (WiX maintainers) | pub_date: 2026-02-06 | accessed: 2026-12-23 | confidence: medium | class: licence`

7. WiX v7 lets a Burn bundle choose whether dual-purpose packages install per-user or per-machine, and detects elevation by integrity level. The major release carried breaking changes: Heat was removed, and relative paths in `Files` changed meaning.
   `source: https://www.firegiant.com/blog/2026/2/6/wix-v700-rc1-is-here/ | publisher: FireGiant (WiX maintainers) | pub_date: 2026-02-06 | accessed: 2026-12-23 | confidence: medium | class: compat`

8. NSIS is at version 3.13, "Released September 27th, 2026". I have one source only, and the page footer says it was last edited in 2020, so the version block is probably generated separately.
   `source: https://nsis.sourceforge.io/Download | publisher: NSIS project wiki | pub_date: 2026-09 | accessed: 2026-12-23 | confidence: medium | class: version`

9. NSIS's feature page says "Completely free for any use", "NSIS has a powerful scripting language", plug-in support, "a classic and modern wizard interface", "More than 40 translations", "Optional silent mode" and "Uninstall support (installer can generate an uninstaller)". It does not mention non-administrator installs or signing, and it was last edited on 30 July 2022, which is older than every freshness bar.
   `source: https://nsis.sourceforge.io/Features | publisher: NSIS project wiki | pub_date: 2022-07-30 | accessed: 2026-12-23 | confidence: medium | class: licence`

10. Velopack's latest stable release is 1.2.161 (29 Sep), after 1.2.158 (21 Sep), 1.2.0 (3 Jun) and 1.1.1 (30 May); a pre-release 1.3.39 is dated 17 Oct, and nothing newer was listed. The listing shows no years; 2026 is my inference and is unverified.
    `source: https://github.com/velopack/velopack/releases | publisher: Velopack project (GitHub) | pub_date: 2026-10 | accessed: 2026-12-23 | confidence: medium | class: version`

11. **[load-bearing]** Velopack's `Setup.exe` is a "one-click" installer that "will not show any questions / wizards to the user" and extracts to `%LocalAppData%\{packId}` (`--installto` overrides the root). During its updates "The `current` directory will be fully replaced", and `Update.exe` and `sq.version` "are crucial". The page does not address an application that uses a different updater.
    `source: https://docs.velopack.io/packaging/installer | publisher: Velopack documentation | pub_date: unknown | accessed: 2026-12-23 | confidence: high | class: behaviour`

12. Velopack can also emit an MSI (`--msi`) with "full Windows Installer integration", optional welcome, licence, readme and conclusion pages, and silent install by `msiexec /i MyApp.msi /qn VELOPACK_INSTALLDIR=…`. Its per-machine mode installs to Program Files and requires elevation.
    `source: https://docs.velopack.io/packaging/installer | publisher: Velopack documentation | pub_date: unknown | accessed: 2026-12-23 | confidence: high | class: behaviour`

13. **[load-bearing]** MSIX packages install per user, by default under `C:\Program Files\WindowsApps\<package_full_name>`. "After deployment, package files are marked read-only, and are heavily locked down by the operating system (OS). Windows prevents apps from launching if those files are tampered with", and "Writes to files/folders in the app package aren't allowed."
    `source: https://learn.microsoft.com/en-us/windows/msix/desktop/desktop-to-uwp-behind-the-scenes | publisher: Microsoft Learn | pub_date: 2026-10-12 | accessed: 2026-12-23 | confidence: high | class: behaviour`

14. For virtualised MSIX apps on Windows 10 1903 and later, new files under `AppData\Local` and `AppData\Roaming` go to a private per-user, per-package location; uninstall removes the package folder and those redirected writes. Inference: version folders that such an app unpacks under `%LOCALAPPDATA%` would land in the redirected store, not at the real path a Task Scheduler task points to.
    `source: https://learn.microsoft.com/en-us/windows/msix/desktop/desktop-to-uwp-behind-the-scenes | publisher: Microsoft Learn | pub_date: 2026-10-12 | accessed: 2026-12-23 | confidence: medium | class: behaviour`

15. **[load-bearing]** Microsoft defines Windows Installer resiliency as recovery "from situations in which a vital component is missing, or has been replaced by an incompatible version", and says the installer can "reinstall damaged shortcuts, registry entries, and other components without having to rerun setup". The page does not describe the trigger, so key paths and advertised shortcuts remain my unverified belief. Inference: files an MSI installed and the updater later deletes or replaces can be restored by a repair, depending on authoring. The page was updated 2025-03-11, older than the 6-month bar.
    `source: https://learn.microsoft.com/en-us/windows/win32/msi/resiliency | publisher: Microsoft Learn | pub_date: 2025-03-11 | accessed: 2026-12-23 | confidence: medium | class: behaviour`

16. The winget manifest (schema 1.28.0) lists installer types "exe, msi, msix, inno, wix, nullsoft, appx, font". "When Nullsoft or Inno are specified, the client will automatically set the silent and silent with progress install behaviors". The documented switches are MSI `/q`, Inno Setup `/SILENT or /VERYSILENT` and Nullsoft `/S`, and "All tools must support a silent install."
    `source: https://learn.microsoft.com/en-us/windows/package-manager/package/manifest | publisher: Microsoft Learn | pub_date: 2026-12-18 | accessed: 2026-12-23 | confidence: high | class: compat`

17. winget correlates a manifest with the installed program through Add/Remove Programs: `PackageName` and `Publisher` "should match the entry made in Add / Remove Programs … to support export, and upgrade", and MSI packages should list their product code. Inference: an application that updates itself must keep that entry's version current, or winget will offer an upgrade it does not need.
    `source: https://learn.microsoft.com/en-us/windows/package-manager/package/manifest | publisher: Microsoft Learn | pub_date: 2026-12-18 | accessed: 2026-12-23 | confidence: medium | class: pattern`

18. Velopack's 2026 release notes show its MSI path still changing: 1.1.1 added an MSI install-location override, 1.2.158 fixed the quiet-install default location and renamed two MSI options, and pre-release 1.3.39 fixes MSI uninstall cleanup and user-data loss on MSI upgrade.
    `source: https://github.com/velopack/velopack/releases | publisher: Velopack project (GitHub) | pub_date: 2026-10 | accessed: 2026-12-23 | confidence: medium | class: ecosystem`

## Evidence matrix

| Requirement | Inno Setup 7 | NSIS 3 | WiX 7 (MSI + Burn) |
|---|---|---|---|
| G1 wizard | Standard resizable wizard (F3) | Classic and modern wizard, or custom (F9) | Not evidenced for WiX's own dialogs |
| G2 per-user, no admin | "Non administrative installations" supported (F3) | Not evidenced in pages read | Burn can choose per-user scope (F7) |
| G3 coexist with own updater | No repair mechanism in the feature list; uninstall is scriptable (F3). Absence of repair is not positively evidenced. | Uninstaller is generated from the script (F9). Absence of repair is not positively evidenced. | Windows Installer can reinstall missing or replaced components (F15); risk depends on authoring |
| G4 unattended CI build | Not evidenced | Not evidenced | CLI tools need an OSMF EULA acknowledgement (F6); mechanism not read |
| G5 licence, free OSS/personal use | Non-commercial users not asked to pay; threshold USD 5000, donations count (F2) | "Completely free for any use" (F9); licence text not read | Source free; binaries under OSMF EULA; fee applies above US$10,000 revenue (F5, F6) |
| G6 Authenticode | Signed installs and uninstalls supported (F3) | Not evidenced | Not evidenced |
| Cost (3) | Free below threshold; commercial price not visible (F2) | Free (F9) | Free below threshold; fee amount not found (F5, F6) |
| Maintenance health (3) | 7.1.1 on 2026-10-28, preview 2026-11-23, 6.7.4 kept current (F1) | 3.13 on 2026-09-27; earlier cadence not read (F8) | 7.0.1 on 2026-10-26; one patch since 7.0.0 in April; breaking changes at each major (F4, F7) |
| Custom steps (3) | Pascal script and run-program steps (F3); task, JSON and WebView2 specifics not read | Script language and plug-ins, "checks for the target system" (F9); specifics not read | Not evidenced |
| Clean uninstall, repair by re-run (2) | "Complete uninstall capabilities", scriptable uninstall (F3); re-run repair not evidenced | Generated uninstaller (F9); re-run repair not evidenced | Native repair exists (F15); removal of unowned folders not evidenced |
| winget (1) | Type `inno`; silent switches set automatically (F16) | Type `nullsoft`; silent switches set automatically (F16) | Types `wix` and `msi`; `/q`; product code in manifest (F16, F17) |
| Polish and English (1) | Multilingual installs (F3); Polish not confirmed | "More than 40 translations" (F9); Polish not confirmed | Not evidenced |
| Learning curve (1) | Not evidenced | Not evidenced | Not evidenced |

## Contradictions

- **WiX fee scope.** The v6.0.2 release notes say use "requires an Open Source Maintenance Fee" whenever the project is used to generate revenue. The v7 notes say only that binaries require adherence to the OSMF EULA, and the FireGiant post adds a US$10,000 threshold. Both are on https://github.com/wixtoolset/wix/releases and https://www.firegiant.com/blog/2026/2/6/wix-v700-rc1-is-here/. The later terms win by recency, but the EULA text itself was not read.
- **Inno Setup "free" status.** https://jrsoftware.org/isinfo.php says "All commercial users … are requested to purchase a commercial license" and mentions "restrictions on distribution and use". https://jrsoftware.org/isorder.php says purchase is "not strictly required". https://jrsoftware.org/isdl.php asks every visitor to "purchase a commercial license or donate" and names no non-commercial exemption. The pages agree in substance, but an open-source project that receives more than USD 5000 a year in donations counts as commercial.
- **NSIS page dates.** https://nsis.sourceforge.io/Download shows a 2026 release with a 2020 edit date, and https://nsis.sourceforge.io/Features was last edited in 2022. The feature list may not describe 3.13.
- **WiX v7.0.0 date.** The GitHub listing gives 6 April 2026; a search summary said Wikipedia gives 7 April (page not opened).

## Leads

These URLs came from search results and were not opened; they are pointers, not evidence.

- **Inno Setup:** verify `[UninstallDelete]`, `PrivilegesRequired=lowest`, the command-line compiler on a CI runner and the Polish translation in the help. Also read the [commercial terms](https://jrsoftware.org/isorder-terms.php) (reportedly updated 2026-08-13) and the [version 7 notes](https://jrsoftware.org/files/is7-whatsnew.htm).
- **Inno Setup per-user pain points:** threads on [uninstall asking for admin after a per-user install](https://groups.google.com/g/innosetup/c/7CBFESs79eQ), [Windows Administrator Protection](https://groups.google.com/g/innosetup/c/TioOjGm5zJk) and [user-only install problems](https://groups.google.com/g/innosetup/c/plGs4SzPa4o). Also an [updater failing when per-user and system-wide installs coexist](https://forum.cursor.com/t/windows-updater-fails-with-dual-install-system-wide-per-user-and-leaks-2gb-of-temp-folders/159479) and a [failed current-user install](https://gitlab.com/gitlab-org/cli/-/issues/8067).
- **winget and self-updating apps:** an [app whose updater leaves the registry version stale](https://forum.obsidian.md/t/obsidian-doesnt-update-version-in-register-when-auto-updating/90667), winget-cli issues [1375](https://github.com/microsoft/winget-cli/issues/1375) and [2995](https://www.github.com/microsoft/winget-cli/issues/2995), and [discussion 3463](https://github.com/microsoft/winget-cli/discussions/3463). Check the 1.28.0 installer schema for `UpgradeBehavior` and any explicit-upgrade flag.
- **WiX:** the [release notes](https://docs.firegiant.com/wix/releasenotes/) and [what's new](https://docs.firegiant.com/wix/whatsnew/) pages, the OSMF v1.1 write-up and EULA text, and the fee amount. Test whether a per-user MSI without advertised shortcuts ever repairs files an external updater removed.
- **MSI self-repair reports:** vendor articles on [self-repair of user resources](https://www.advancedinstaller.com/ways-of-handling-user-resources-in-msi.html) (written by a competing vendor) and a KB on an [application that reinstalls itself at launch](https://community.revenera.com/s/article/application-continues-to-reinstall-itself-when-launched).
- **NSIS:** the [per-user example script](https://nsis.sourceforge.io/Examples/install-per-user.nsi), [RequestExecutionLevel](https://nsis.sourceforge.io/Reference/RequestExecutionLevel), the [MultiUser header](https://nsis.sourceforge.io/Docs/MultiUser/Readme.html) and the [NsisMultiUser plug-in](https://www.github.com/Drizin/NsisMultiUser).
- **Velopack and Squirrel:** the [Windows layout page](https://docs.velopack.io/packaging/operating-systems/windows), the [FAQ](https://docs.velopack.io/troubleshooting/faq), the [Squirrel migration guide](https://docs.velopack.io/migrating/squirrel) and the [Clowd.Squirrel README](https://www.GitHub.com/clowd/Clowd.Squirrel).
- **Wildcard:** [WixSharp's managed setup model](https://github.com/oleg-shilo/wixsharp/wiki/Managed-Setup-Model) and its [NuGet page](https://www.nuget.org/packages/wixsharp).
- **Advanced Installer:** the [price page](https://www.advancedinstaller.com/purchase.html) needs a browser; its [WiX fee comparison](https://www.advancedinstaller.com/versus/wix-toolset/wix-toolset-introduced-maintenance-fee.html) is vendor-written.
- **WebView2 Runtime:** Microsoft's guidance on per-user bootstrapper install was not searched.

## Not found

- Price amounts: the Inno Setup order page showed tiers but no figures, the WiX fee amount appears in neither source read, and the Advanced Installer page returned HTTP 403.
- A second independent source for any version claim (F1, F4, F8, F10) and for the licence facts that separate the finalists (F2, F6).
- Licence text for NSIS and Velopack, and a primary source for Squirrel's maintenance status.
- G4 evidence (unattended build on a GitHub Actions Windows runner) for any finalist, and G6 evidence for NSIS and WiX.
- Per-user install evidence for NSIS from a page I opened.
- How each finalist's uninstaller removes folders it did not write, and whether re-running an Inno Setup or NSIS installer repairs an install.
- Polish language support for any finalist.
- How to write the specific custom steps (scheduled task, JSON file, WebView2 check, program detection) in any finalist.
- Reports from teams 6 to 12 months in (question 5): only F18 and the unopened leads above; no pain point was checked against a current version.
- Migration cost away from any finalist: no source read.
- The full winget installer-type list (the page read omits `burn`, `portable` and `zip`, which I believe exist) and its guidance for self-updating applications.
- A wildcard candidate that passes the gates.
