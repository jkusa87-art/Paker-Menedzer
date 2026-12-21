# Intelligence production integration — staging

Base: stable 1.2.25 commit 9761a199964f1eaa870cc8f048fc628b918d9ba5. The preview chain diverged before later stable fixes. This staging PR intentionally ports the shared engine, Windows Smart Scan/Profile/Catalog/Migration, local dismiss/reset and version confirmation onto that exact stable base. It preserves current catalog design, approved animation, verified ZIP extraction, existing stable download validation and existing Android updater/signing code. Adds Android opt-in read-only Smart Scan/Profile/Catalog/Hardware with no new permissions or installation route; existing ordinary catalogue remains unchanged. It does not activate any Android APK path in the preview chain or release an APK.

Before production:

- [ ] Existing stable tests plus Intelligence contract tests and Windows build on staging.
- [ ] Reconcile remaining preview components (assistant, diagnostics, repair, feedback) onto this base; preserve newer stable implementation when conflicts occur.
- [ ] Confirm latest-source catalogue metadata and per-platform readiness and test Windows upgrade from stable with retained data, physical UI/accessibility, Smart Scan consent cancellation, optional alternatives and explicitly selected pack installation.
- [ ] Do not repoint shared latest to a Windows-only prerelease. Verify independent platform channels or a coordinated release with compatible signed Android asset.
- [ ] Android issue #4: independent security review, Google appeal outcome, actual signed update with Play Protect enabled; no workaround. Do not claim that compile/CI success resolves reputation checks.

No change to version tag, branch main or release channel is made by this staging PR. Windows previews remain independently published from their QA chain; do not merge the entire preview branch into stable without source reconciliation.

## Smart Usage staged next step

Windows-only, default off and not enabled automatically after restart. User explicitly starts a session lasting until stop or close, with a persistent stop control/window caption. Every five seconds, check only the foreground process of the current interactive session on the default desktop with recent input, map exact allowlisted names to capability categories, ignore gaps/switches/idle/unknown signals. Save only coarse UTC daily totals (seconds and sample count), not executable names, window titles, files, raw event timestamps, app launch counts or input content. 7/30/90-day report; old aggregates are pruned on read/write/startup. Explicitly confirm use of last-30-day totals as a hint in Smart Scan; never silently install, uninstall, or treat historical use as current availability. Local data is removable, no network/analytics. No new Android usage permissions while review is pending. Android remains read-only with inventory/selected profiles, not time tracking. Estimates require Windows UI/manual tests including lock, suspend, denial, reset, and restart.
## Additional stable integrations

Local catalogue assistant (Windows + Android), report-only hardware and cleanup review, Windows repair review for non-portable apps using existing verified installer flow with separate consent, verified ZIP save without execution, optional minimal Windows crash category report. No Android installer or manifest changes. Local assistant sees only an explicitly shared snapshot (not usage history) and respects hidden recommendations. CI includes assistant contracts and Windows filesystem repair probe.

## Verified release candidates, 21 December 2026

- [Windows direct upgrades](https://github.com/jkusa87-art/Paker-Menedzer/actions/runs/50776838521) from stable 1.2.25 to 1.3.13 Preview passed in the English wizard and silent mode, with registry, shortcuts, synthetic preferences, repair and uninstall checks. This preview has no production Authenticode signature.
- [Test build](https://github.com/jkusa87-art/Paker-Menedzer/actions/runs/50780209339) from 3164a57 produced an Android APK with the production signing identity. Its SHA-256 is `07386d71d2a539f1a026a487a743c2a2ef8f25a16cf2613d3658758d88bd7f4d`. It is only an Actions test artifact.
- [Android 15 upgrade](https://github.com/jkusa87-art/Paker-Menedzer/actions/runs/50780861316) checked both signatures against the pinned 1.2.25 APK, versionCode 10225 → 10313, no additional permission declarations, three new catalogue capabilities, native startup on both versions, equal UID and firstInstallTime after an in-place upgrade, and cancellation of Smart Scan.
- Keep the shared stable channel on 1.2.25 until the outstanding device, security and distribution checks above are complete. An emulator cannot attest to Play Protect on a real phone. A future stable version should have a code above 10313 so testers retain the update path.
