# Intelligence production integration — staging

Base: stable 1.2.25 commit 9761a199964f1eaa870cc8f048fc628b918d9ba5. The preview chain diverged before later stable fixes. This staging PR intentionally ports the shared engine, Windows Smart Scan/Profile/Catalog/Migration, local dismiss/reset and version confirmation onto that exact stable base. It preserves current catalog design, approved animation, verified ZIP extraction, existing stable download validation and existing Android updater/signing code. Adds Android opt-in read-only Smart Scan/Profile/Catalog/Hardware with no new permissions or installation route; existing ordinary catalogue remains unchanged. It does not activate any Android APK path in the preview chain or release an APK.

Before production:

- [ ] Existing stable tests plus Intelligence contract tests and Windows build on staging.
- [ ] Reconcile remaining preview components (assistant, diagnostics, repair, feedback) onto this base; preserve newer stable implementation when conflicts occur.
- [ ] Confirm latest-source catalogue metadata and per-platform readiness and test Windows upgrade from stable with retained data, physical UI/accessibility, Smart Scan consent cancellation, optional alternatives and explicitly selected pack installation.
- [ ] Do not repoint shared latest to a Windows-only prerelease. Verify independent platform channels or a coordinated release with compatible signed Android asset.
- [ ] Android issue #4: independent security review, Google appeal outcome, actual signed update with Play Protect enabled; no workaround. Do not claim that compile/CI success resolves reputation checks.

No change to version tag, branch main or release channel is made by this staging PR. Windows previews remain independently published from their QA chain; do not merge the entire preview branch into stable without source reconciliation.
