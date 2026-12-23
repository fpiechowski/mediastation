# A4 code signing and SmartScreen (round 1)

## Findings

Evidence base: 12 pages opened this run, 23 tool calls in total. The four Microsoft Learn pages came back as full text. The other pages came through the fetch tool's summarising model, so their quotes are relayed, not read directly. Items known only from search-result summaries are in "Leads", not here.

**Question 1: what Windows 11 shows**

1. **[load-bearing]** An unsigned file gets the "Windows protected your PC" warning and the user must choose "Run anyway"; enterprise policy can prevent that. A file signed with a valid OV or EV certificate that has no reputation also gets a warning ("flagged as unrecognized until reputation accumulates"), but the verified publisher name is shown.
   source: https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/smartscreen-reputation | publisher: Microsoft Learn | pub_date: 2026-08-17 | accessed: 2026-12-23 | confidence: high | class: behaviour

2. SmartScreen uses two signals, publisher (certificate) reputation and file-hash reputation. The prompt stops after enough download history: "no exact threshold, but it can take several weeks and hundreds of clean installs from a wide audience". Unsigned files start at zero with each new version; files signed with the same certificate can inherit its reputation.
   source: https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/smartscreen-reputation | publisher: Microsoft Learn | pub_date: 2026-08-17 | accessed: 2026-12-23 | confidence: high | class: behaviour

3. **[load-bearing]** An EV certificate no longer gives immediate SmartScreen reputation. Microsoft says "That behavior was removed in 2024" and that paying the EV premium only to avoid SmartScreen warnings "is no longer justified"; a CA states "EV and OV are treated equally since March 2024".
   source: https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/code-signing-options | publisher: Microsoft Learn | pub_date: 2026-11-10 | accessed: 2026-12-23 | confidence: high | class: behaviour
   source: https://www.ssl.com/certificates/code-signing/ | publisher: SSL.com (a CA that sells certificates) | pub_date: unknown | accessed: 2026-12-23 | confidence: medium | class: behaviour

4. Smart App Control first asks Microsoft's cloud service for the app's reputation. If the service cannot make a confident prediction, the app runs only with a valid signature; an unsigned or invalidly signed app is blocked, and "There is currently no way to bypass Smart App Control protection for individual apps."
   source: https://support.microsoft.com/windows/smart-app-control-faq-285ea03d-fa88-4d56-882e-6698afdb7003 | publisher: Microsoft Support | pub_date: unknown | accessed: 2026-12-23 | confidence: high | class: behaviour

5. Smart App Control is not on every device: it can be off when the device is enterprise-managed, has developer mode configured, runs S mode, or has optional diagnostic data off. The FAQ says "Recent Windows updates allow Smart App Control to be enabled without requiring a clean installation" (no version named).
   source: https://support.microsoft.com/windows/smart-app-control-faq-285ea03d-fa88-4d56-882e-6698afdb7003 | publisher: Microsoft Support | pub_date: unknown | accessed: 2026-12-23 | confidence: medium | class: behaviour

6. Microsoft describes the shell check in terms of the Mark of the Web: "When a file is downloaded and tagged with a Mark-of-the-Web (MotW), SmartScreen in Windows Shell scans it when opened", controlled by the "Check apps and files" setting. This source is older than the 12-month bar for behaviour.
   source: https://support.microsoft.com/en-US/servicing/os/windows/docs/2025/10/smartscreen-deprecation-in-internet-explorer-and-ie-mode-in-windows-11 | publisher: Microsoft Support | pub_date: 2025-11-04 | accessed: 2026-12-23 | confidence: medium | class: behaviour

**Question 2: signing options, eligibility and cost**

7. **[load-bearing]** An MSIX package published through the Microsoft Store is re-signed by Microsoft at no cost, is available worldwide, shows no SmartScreen warning, and the developer account is free. An MSI or EXE installer submitted to the Store is not re-signed: the publisher must sign it with a certificate from a Microsoft Trusted Root Program CA.
   source: https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/code-signing-options | publisher: Microsoft Learn | pub_date: 2026-11-10 | accessed: 2026-12-23 | confidence: high | class: eligibility

8. **[load-bearing]** Azure Artifact Signing (formerly Trusted Signing) issues Public Trust certificates to organizations in the EU (and the US, Canada, UK and others), but "Individual developers must be located in the United States or Canada". An individual in Poland is not eligible as an individual. Both sources are Microsoft, so they are not independent.
   source: https://learn.microsoft.com/en-us/azure/artifact-signing/quickstart | publisher: Microsoft Learn | pub_date: 2026-11-20 | accessed: 2026-12-23 | confidence: high | class: eligibility
   source: https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/code-signing-options | publisher: Microsoft Learn | pub_date: 2026-11-10 | accessed: 2026-12-23 | confidence: high | class: eligibility

9. Artifact Signing organization validation asks for a legal business entity, a business identifier, a website and an email address on the entity's own domain; processing takes "from 1 to 30 business days". The service has resource regions in Poland Central, West Europe and North Europe, which is separate from identity eligibility.
   source: https://learn.microsoft.com/en-us/azure/artifact-signing/quickstart | publisher: Microsoft Learn | pub_date: 2026-11-20 | accessed: 2026-12-23 | confidence: high | class: eligibility

10. Artifact Signing costs "Approximately $9.99/month" (about $120 per year by my arithmetic). The Basic tier includes 5,000 signatures per month and Premium 100,000. The Azure pricing page rendered no amounts, so the figure rests on two Microsoft Learn pages only, one of them older than the 3-month bar.
    source: https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/code-signing-options | publisher: Microsoft Learn | pub_date: 2026-11-10 | accessed: 2026-12-23 | confidence: medium | class: pricing
    source: https://azure.microsoft.com/en-us/pricing/details/artifact-signing/ | publisher: Microsoft Azure | pub_date: unknown | accessed: 2026-12-23 | confidence: medium | class: pricing

11. **[load-bearing]** Certum lists "Open Source Code Signing in the Cloud" at €49.00, "Open Source Code Signing - set" (card and reader, inferred from the listing) at €69.00, and "Open Source Code Signing - code" at €25.00. The page shows the same figure as net and gross, and gives no validity period. Only one publisher (two Certum pages) supports these prices.
    source: https://shop.certum.eu/code-signing.html | publisher: Certum (Asseco Data Systems) | pub_date: unknown | accessed: 2026-12-23 | confidence: medium | class: pricing
    source: https://shop.certum.eu/open-source-code-signing-on-simplysign.html | publisher: Certum (Asseco Data Systems) | pub_date: unknown | accessed: 2026-12-23 | confidence: medium | class: pricing

12. The Certum Open Source certificate carries "natural person data prefixed with 'Open Source Developer' phrase". The cloud product needs no physical card or reader and has a "certificate usage limit of 5000 signatures per month". Certum states it is "Trusted by Microsoft, also for building the reputation of Microsoft SmartScreen Filter".
    source: https://shop.certum.eu/open-source-code-signing-on-simplysign.html | publisher: Certum (Asseco Data Systems) | pub_date: unknown | accessed: 2026-12-23 | confidence: medium | class: eligibility

13. SignPath Foundation signs for free under these conditions:
    - an OSI-approved licence "without commercial dual-licensing", with no proprietary component;
    - a project that is actively maintained and "already be released in the form that should be signed";
    - no malware and no vulnerability-exploiting features;
    - a "Code signing policy" on the project's home page;
    - multi-factor authentication for all team members.

    source: https://signpath.org/terms | publisher: SignPath Foundation | pub_date: unknown (page labelled draft) | accessed: 2026-12-23 | confidence: medium | class: eligibility

14. With SignPath Foundation, "The code signing certificate is issued to SignPath Foundation" and it "is the publisher of the OSS project", so the developer's own name is not the publisher. "Every release needs manual approval for signing", downloadable executables need "a certain verifiable reputation", and "We're under no obligation to accept your project". The page gives no numeric limits.
    source: https://signpath.org/terms | publisher: SignPath Foundation | pub_date: unknown (page labelled draft) | accessed: 2026-12-23 | confidence: medium | class: eligibility

15. Commercial certificates: Microsoft gives "$150–300/year" for OV and "$400+/year" for EV. Certum lists Standard Code Signing from €139 (code), €169 (set) and €209 (cloud), and EV from €329, €359 and €379. The two independent sources agree on the range.
    source: https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/code-signing-options | publisher: Microsoft Learn | pub_date: 2026-11-10 | accessed: 2026-12-23 | confidence: medium | class: pricing
    source: https://shop.certum.eu/code-signing.html | publisher: Certum (Asseco Data Systems) | pub_date: unknown | accessed: 2026-12-23 | confidence: medium | class: pricing

16. Maximum validity: "For Code Signing Certificates issued on or after March 1st, 2026, the validity period MUST NOT exceed 460 days" (39 months before that date). Every publicly trusted certificate is therefore renewed about once a year.
    source: https://cabforum.org/working-groups/code-signing/requirements/ | publisher: CA/Browser Forum (Baseline Requirements v3.12.0) | pub_date: 2026-12-15 | accessed: 2026-12-23 | confidence: high | class: compat

17. Since 1 June 2023 the subscriber's private key for any code signing certificate (EV and non-EV) must be in a hardware crypto module certified to "at least FIPS 140-2 Level 2 or Common Criteria EAL 4+". The three allowed forms are the subscriber's own hardware module, a cloud-based key generation and protection solution, or a Signing Service.
    source: https://cabforum.org/working-groups/code-signing/requirements/ | publisher: CA/Browser Forum (Baseline Requirements v3.12.0) | pub_date: 2026-12-15 | accessed: 2026-12-23 | confidence: high | class: compat

18. A natural person can get a commercial certificate from at least one CA: SSL.com sells an IV certificate "For individual developers" with "No business docs required". Its page showed no prices. Microsoft's page describes OV validation as validation of "your organization's legal identity".
    source: https://www.ssl.com/certificates/code-signing/ | publisher: SSL.com (a CA that sells certificates) | pub_date: unknown | accessed: 2026-12-23 | confidence: medium | class: eligibility

**Question 3: GitHub Actions**

19. Artifact Signing has an official action, `azure/artifact-signing-action@v2`. It runs on Windows runners only (windows-2025 and windows-2022, no Arm), signs through signtool, and needs the "Artifact Signing Certificate Profile Signer" role. It authenticates with OpenID Connect federated credentials through `azure/login@v3`, or with an app registration's tenant ID, client ID and client secret. Timestamping is needed for signatures to stay valid beyond three days, and no hardware token is involved. The old `Azure/trusted-signing-action` address resolves to this repository.
    source: https://github.com/Azure/artifact-signing-action | publisher: Microsoft Azure (GitHub) | pub_date: unknown | accessed: 2026-12-23 | confidence: high | class: compat

20. Certum describes its cloud signing as an interactive flow: a mobile app for Android or iOS generates access codes, and SimplySign Desktop connects the computer to a virtual card in the cloud. The product page says nothing about automated or CI use. The card set needs a physical card and reader; that it cannot work on a GitHub-hosted runner is my inference, not a quoted statement.
    source: https://shop.certum.eu/open-source-code-signing-on-simplysign.html | publisher: Certum (Asseco Data Systems) | pub_date: unknown | accessed: 2026-12-23 | confidence: medium | class: compat

21. SignPath Foundation requires that "Binary artifacts must be built from source code in a verifiable way" by an automated build, with build scripts and CI configuration in the repository. The terms page names no CI system.
    source: https://signpath.org/terms | publisher: SignPath Foundation | pub_date: unknown (page labelled draft) | accessed: 2026-12-23 | confidence: medium | class: compat

22. A commercial certificate does not have to block CI. Microsoft says "Most CAs provide a compatible USB token or cloud HSM option", and SSL.com says its cloud HSM service signs "from CI/CD pipelines (GitHub Actions, Jenkins, Azure DevOps, GitLab CI) via REST API". A USB token alone cannot be reached from a hosted runner (my inference).
    source: https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/code-signing-options | publisher: Microsoft Learn | pub_date: 2026-11-10 | accessed: 2026-12-23 | confidence: medium | class: compat
    source: https://www.ssl.com/certificates/code-signing/ | publisher: SSL.com (a CA that sells certificates) | pub_date: unknown | accessed: 2026-12-23 | confidence: medium | class: compat

**Question 4: files that the application's own updater downloads**

23. **[load-bearing]** Smart App Control does not depend on how a file arrived: "Smart App Control signature checks apply to all executable files, not just those downloaded from the Internet", and it "will block execution of unsigned files unless the file has a positive reputation". Unsigned binaries unpacked by an updater are therefore in its scope on a device where it is on.
    source: https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/smartscreen-reputation | publisher: Microsoft Learn | pub_date: 2026-08-17 | accessed: 2026-12-23 | confidence: high | class: behaviour

24. For SmartScreen, Microsoft's pages speak only of "downloaded files" and of files "tagged with a Mark-of-the-Web". No Microsoft document read in this run states that a file without the Mark of the Web is skipped. That an updater's download avoids SmartScreen is an inference from these texts, not a documented rule.
    source: https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/smartscreen-reputation | publisher: Microsoft Learn | pub_date: 2026-08-17 | accessed: 2026-12-23 | confidence: low | class: behaviour

**Question 5: false positives (partial, from pages already opened)**

25. "There is no need (or mechanism) to manually submit a file for SmartScreen reputation review for consumer endpoints. Reputation builds organically through download volume." Microsoft mentions the Security Intelligence portal (https://www.microsoft.com/en-us/wdsi/filesubmission) only as an option for enterprise IT administrators.
    source: https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/smartscreen-reputation | publisher: Microsoft Learn | pub_date: 2026-08-17 | accessed: 2026-12-23 | confidence: high | class: behaviour

26. Microsoft's advice: sign every release, do not modify signed files, "Use a consistent signing identity — changing your signing certificate affects the publisher trust signal", and do not sign files with unwanted-application behaviour or the certificate "may develop negative reputation".
    source: https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/smartscreen-reputation | publisher: Microsoft Learn | pub_date: 2026-08-17 | accessed: 2026-12-23 | confidence: high | class: pattern

## Options table

| Option | Eligibility for an EU individual | Yearly cost | CI fit (GitHub Actions) | SmartScreen effect |
| --- | --- | --- | --- | --- |
| No signature | Open to all | None | No signing step | Warning with "Run anyway" on every version [1, 2]; Smart App Control blocks without positive reputation [4, 23] |
| Azure Artifact Signing | Not eligible as an individual; EU organizations are [8, 9] | About $120 ($9.99 per month) [10] | Official action, Windows runner, OIDC or client secret, no token [19] | Warning at first; publisher reputation builds over releases [1, 2] |
| Certum Open Source, cloud | Issued to a natural person as "Open Source Developer" [12]; documents required not confirmed | €49 per certificate; validity not confirmed, at most 460 days [11, 16] | Interactive app flow; no vendor CI statement found [20] | Warning at first, as for any valid certificate [1]; Certum claims reputation building [12] |
| Certum Open Source, card set | Same as above [12] | €69 for the set, €25 for a certificate on an existing card [11] | Physical card and reader [20] | Same as above [1] |
| SignPath Foundation | Any qualifying open-source project; acceptance is discretionary [13, 14] | Free [13] | Verifiable automated build and manual approval for each release [14, 21] | Publisher shown is SignPath Foundation [14]; reputation state of its certificate not found |
| Commercial OV or IV certificate | IV for individuals at one CA [18]; OV described as for organizations [18] | $150–300; Certum Standard from €139–209 [15] | Token blocks hosted CI; cloud HSM or signing service works [17, 22] | Warning at first; reputation builds [1, 2] |
| Commercial EV certificate | Not researched for individuals | $400 and up; Certum EV from €329–379 [15] | Same key rule as OV [17, 22] | Same as OV since 2024 [3] |
| Microsoft Store, MSIX | Worldwide, free account [7] | Free [7] | Not researched | No warning [7] |
| Microsoft Store, MSI or EXE | Worldwide, but needs the developer's own certificate [7] | Cost of that certificate [7, 15] | As for that certificate | No SmartScreen prompt during Store install [7] |

## Contradictions

- **Artifact Signing, countries for organizations.** The quickstart (2026-11-20) lists the US, Canada, the EU, the UK, Australia, New Zealand, Japan, South Korea, Singapore, Switzerland, Norway and Israel. The code-signing-options page (2026-11-10) lists only the USA, Canada, the EU and the UK. The newer page is broader; both agree on individuals.
- **Artifact Signing, individual onboarding.** Both Learn pages say individuals in the US and Canada are eligible. A search summary of a Microsoft Q&A community answer (https://learn.microsoft.com/en-us/answers/questions/5810735/cant-create-a-new-trusted-signing-individual-ident, not opened; the summary dated these sources October 2025 to March 2026) says individual onboarding was paused and new subscriptions were limited to US and Canada organizations with three years of history. The Learn pages are newer and official.
- **Smart App Control, turning it on.** The same Microsoft FAQ (https://support.microsoft.com/windows/smart-app-control-faq-285ea03d-fa88-4d56-882e-6698afdb7003) says recent updates allow enabling without a clean installation, and in another bullet still says "you'll need to reset this PC, or reinstall Windows". Locale versions differ too.
- **Certum Open Source cloud price.** Certum's listing and product page say €49. A search summary attributed €359 to it (that figure is the EV set price on the listing), and a third-party blog (techbullion.com, not opened) says "from $49.99". Certum's own pages win.
- **SSL.com EV key storage.** Its comparison table says "Hardware token, HSM, or eSigner"; its FAQ says EV "requires a hardware security module (YubiKey FIPS token)". Both are on https://www.ssl.com/certificates/code-signing/.
- **Manual submission for SmartScreen.** Microsoft Learn (https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/smartscreen-reputation) says there is no mechanism for consumer endpoints. A forum post seen only in a search summary (https://techcommunity.microsoft.com/discussions/microsoftthreatprotection/smartscreen-reputation-issue-for-ev-code-signed-windows-application/4537122) says files must be submitted to Microsoft. Learn wins on publisher quality.

## Leads

None of the pages below was opened; each note is from a search summary.

- **Sole proprietor as an organization.** Does a Polish sole proprietorship count as an organization for Artifact Signing? A Microsoft Q&A on an Irish sole trader says one treated as an individual does not qualify: https://learn.microsoft.com/en-us/answers/questions/5915697/can-an-irish-sole-trader-(non-incorporated)-qualif
- **Artifact Signing and reputation.** A Q&A reports "unrecognized app" only for files signed with a new 2026-12-13 certificate: https://learn.microsoft.com/en-us/answers/questions/6102891/artifact-signing-smartscreen-unrecognized-app-only
- **Certum validity and documents.** The offer page reportedly gives 1 year and issuance in 1–5 days: https://www.certum.eu/en/cert_offer_code_signing/ . Required documents: https://support.certum.eu/en/code-signing-required-documents/
- **Certum cloud in CI.** A third-party tool `ssign` (https://docs.rs/ssign) reportedly signs without SimplySign Desktop and stores the email and the TOTP seed as secrets; its README warns that the seed lets anyone sign until the QR code is reissued. A Marketplace "Windows App Signing Setup Action" is also reported.
- **SignPath in CI.** https://docs.signpath.io/trusted-build-systems/github and https://github.com/SignPath (its `github-actions` repository), plus the programme page https://about.signpath.io/product/open-source
- **Microsoft Store.** Free individual registration, announced 2025-09-10: https://blogs.windows.com/windowsdeveloper/2025/09/10/free-developer-registration-for-individual-developers-on-microsoft-store/ . Still open: Store policy for an app that updates itself from outside the Store.
- **Smart App Control for developers.** The FAQ links "Sign your app for Smart App Control compliance". Open questions: which signatures it accepts, and whether each DLL of a self-contained .NET application needs one.
- **False positives.** https://learn.microsoft.com/defender-xdr/developer-faq (reportedly no allow-list requests; submit through the portal) and https://textslashplain.com/2026/01/27/microsoft-defender-false-positives/
- **Prices.** SSL.com's product pages for IV, OV and EV, and the Azure Retail Prices API for the Premium tier.
- **Renewal.** With 460-day certificates, how much publisher reputation survives each yearly renewal: https://learn.microsoft.com/en-us/answers/questions/5900208/smartscreen-reputation-reset-following-ev-certific

## Not found

- **Question 5 was not reached.** No project issue tracker or report on antivirus false positives for unsigned or newly signed installers, or for self-contained .NET executables, was opened. Findings 25 and 26 are the only evidence.
- An explicit Microsoft statement that SmartScreen skips a file without the Mark of the Web (one filtered search; only statements about tagged files).
- Whether a zip that an application downloads and unpacks ever gets the Mark of the Web (not searched).
- What Edge itself shows in its download list for an unsigned or rare file (not searched).
- The Premium tier price and a rendered Basic price on the Azure pricing page (it showed "$-").
- The Certum Open Source validity period, required documents and issuance time on an opened Certum page.
- A second independent source for the Certum Open Source price.
- OV, IV and EV prices from a second CA's own price page (the SSL.com page had none).
- Numeric limits or a date for the SignPath Foundation terms, and the reputation state of its shared certificate.
- How the Microsoft Store path works in a GitHub Actions build, and how an EU individual is verified for a Store account.
- Which share of Windows 11 devices has Smart App Control on, and any regional limits.
