# Digest D2b: unattended Windows sessions, virtual displays, CI (round 1, accessed 2026-11-27)

About 16 tool calls, about 14 distinct sources.

## Claims

- Since Vista and Server 2008, services run in Session 0, and Session 0 is not interactive. A service that expects interaction with the user or the desktop does not work, and window messages between services and apps break. Source: https://learn.microsoft.com/en-us/previous-versions/windows/hardware/design/dn653293(v=vs.85). Microsoft, undated. High (search excerpt). Class: limitation.
- The Interactive Services Detection service (UI0Detect) was removed in Windows 10 1803, Windows 11 and Server 2019/2022. Source: https://www.firedaemon.com/post/microsoft-windows-interactive-services-and-session-0-isolation. FireDaemon, undated. Medium. Class: version-compat.
- UI in Session 0 gets a fixed 1024x768 resolution. Source: https://gitlab.com/gitlab-org/gitlab-runner/-/issues/37955 (GitLab, undated). A Microsoft Q&A post links the same cap to the Hyper-V Video adapter: https://learn.microsoft.com/en-us/answers/questions/5778096/. Medium. Class: limitation.
- A runner installed as a Windows service runs in a non-interactive session, so GUI tests fail or hang. The fix is to run the runner in the foreground under a signed-in user. Source: https://docs.gitlab.com/runner/install/windows.html. GitLab, undated. Medium. Class: limitation.
- Windows can turn off the graphical session when no console or RDP client is connected, which gives black recordings. For one team, autologon plus an autostart script worked; Sysinternals Autologon alone did not. Source: https://symflower.com/en/company/blog/2023/intellij-testing-on-windows/. Symflower, 2023. Medium. Class: limitation.
- SendInput is subject to UIPI: a process can inject input only into processes at an equal or lower integrity level. A block by UIPI shows in neither the return value nor GetLastError. Source: https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendinput. Microsoft, updated 2025-07-01. High (fetched). Class: limitation.
- SetForegroundWindow works only when the calling process meets at least one condition:
  - it is the foreground process;
  - the foreground process started it;
  - there is no foreground window;
  - it received the last input event;
  - it is being debugged.

  The call can still be denied, and then Windows flashes the taskbar button instead. Source: https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-setforegroundwindow. Microsoft, undated. High. Class: limitation.
- When you minimize the RDP client, some clients release the remote display buffer, and UI automation and screen recording fail. The fix is the DWORD `RemoteDesktop_SuppressWhenMinimized=2`, set on the machine that connects. Sources: https://docs.uipath.com/robot/standalone/2024.10/admin-guide/executing-automations-in-minimized-rdp-windows (UiPath) and https://support.smartbear.com/testcomplete/docs/testing-with/running/via-rdp/in-minimized-window.html (SmartBear). Medium-high. Class: limitation.
- Microsoft lists three causes of UI automation failure: UIPI across integrity levels, a UAC prompt on the desktop, and a locked desktop. It tells you to unlock the desktop. Source: https://learn.microsoft.com/en-us/troubleshoot/power-platform/power-automate/desktop-flows/ui-automation/uipi-issues. Microsoft, undated. Medium. Class: limitation.
- IddCx (the Indirect Display Driver model) is user-mode and supports virtual monitors. It has OPM protected-output callbacks, such as `EVT_IDD_CX_MONITOR_OPM_CONFIGURE_PROTECTED_OUTPUT`, and an HDCP SRM hand-off. Sources: https://learn.microsoft.com/en-us/windows-hardware/drivers/display/indirect-display-driver-model-overview and https://learn.microsoft.com/windows-hardware/drivers/ddi/iddcx. Microsoft, undated. Medium. Class: capability. No source in this run shows that a given virtual driver implements OPM, or that a DRM player accepts it.
- VirtualDrivers/Virtual-Display-Driver is MIT-licensed and IddCx-based. It runs on Windows 10 and 11, supports custom resolutions, refresh rates and EDID, and is signed through SignPath. It lists headless servers as a use case. It does not mention HDCP or DRM. Source: https://github.com/VirtualDrivers/Virtual-Display-Driver. Undated. High (fetched). Class: capability.
- The Windows Server 2025 runner image ships with Edge and EdgeDriver. Labels: `windows-latest`, `windows-2025` and `windows-2025-vs2026`. Example: image 20260818.232.1 had Edge 151.0.4129.86. Sources: https://newreleases.io/project/github/actions/runner-images/release/win25%2F20260628.181 and https://github.blog/changelog/2025-04-10-github-actions-macos-15-and-windows-2025-images-are-now-generally-available. GitHub, 2025-2026. Medium. Class: version-compat.
- "Self-hosted runners should almost never be used for public repositories." Do not use `pull_request_target` or `workflow_run` with untrusted code. Source: https://docs.github.com/en/actions/reference/security/secure-use. GitHub, undated. High (fetched). Class: security.
- "In a public repository, scheduled workflows are automatically disabled when no repository activity has occurred in 60 days." Source: https://docs.github.com/en/actions/how-tos/manage-workflow-runs/disable-and-enable-workflows. GitHub, undated. High (fetched). Class: limitation.
- Community reports say a GitHub-hosted runner gives no usable interactive session for GUI tools such as TestComplete. Sources: https://community.smartbear.com/discussions/testcomplete-questions/unable-to-execute-desktop-gui-tests-on-azure-virtual-machine-connected-to-github/263034 and Stack Overflow question 74085088. 2022. Low. Class: limitation.
- Windows Sandbox:
  - It is a disposable VM isolated by the hypervisor.
  - Software installed on the host is not available in it.
  - Networking is on by default, and it supports a virtual GPU.
  - Only one instance runs at a time.
  - It needs Pro, Enterprise or Education.

  Source: https://learn.microsoft.com/en-us/windows/security/application-security/application-isolation/windows-sandbox/. Microsoft, updated 2026-10-08. High (fetched). Class: capability.
- A `.wsb` file has `LogonCommand` and `vGPU`. With vGPU off, the sandbox uses the WARP software rasterizer. Source: https://learn.microsoft.com/en-us/windows/security/application-security/application-isolation/windows-sandbox/windows-sandbox-configure-using-wsb-file. Microsoft, undated. Medium-high. Class: capability.
- Windows containers do not support GUI apps: "Applications requiring a desktop" is in Microsoft's list of unsupported scenarios. Source: https://learn.microsoft.com/en-us/virtualization/windowscontainers/quick-start/lift-shift-to-containers. Microsoft, undated. High. Class: limitation.

## Leads

- The runner-images Windows2025-Readme (HTTP 503 in this run).
- The Task Scheduler non-interactive logon type.
- Whether any IddCx driver reports HDCP.
- The `wsb.exe` command line.
- SEP's pattern: an RDP session opened by wfreerdp from a runner service (https://sep.com/blog/executing-windows-desktop-app-system-tests-in-ci/).

## Searched for and not found

- A GitHub statement about an interactive desktop on hosted Windows runners.
- DRM on hosted runners.
- How secrets behave in pull requests from forks.
- A Microsoft text that ties the Task Scheduler option "run whether user is logged on or not" to Session 0.
- Microsoft text on a locked workstation and SendInput.
- HDCP on virtual displays or dummy plugs.
- Whether Edge is in Windows Sandbox.
