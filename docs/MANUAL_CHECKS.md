# Manual checks

Things a human must look at. Agents never tick these and never claim the feature works. Format: what to run, what to look for.

## From prompt 01

- [ ] **Rotate the GitHub token.** The fine-grained token used by the automation appeared in the prompt text of the working session. Revoke it in GitHub (Settings → Developer settings → Personal access tokens) and issue a new one for the next prompt. Confirm with `git log -p | grep -c ghp_` (should print 0) that no token is in history.
- [ ] **GitHub secret scanning and push protection.** In the repository, Settings → Code security: enable "Secret scanning" and "Push protection". (The automation token cannot be assumed to have administration rights.)
- [ ] **Branch protection.** Require the `ci` checks (build-test on ubuntu and windows, secret-scan, docs-check) on `main`.
- [ ] **SourceLink.** Build a package (`dotnet pack src/Kweb.Syntax -c Release -p:ContinuousIntegrationBuild=true`) and inspect the PDB's Source Link data with a tool such as `dotnet-sourcelink` (https://github.com/dotnet/sourcelink). Look for URLs of the form `raw.githubusercontent.com/adam1442/kweb/<commit>/*`. Not verified by prompt 01.
- [ ] **Legal read of ADR-0002.** The owner should confirm the conclusion "study only, copy nothing" about the HtmlML/WebScene licence (MIT with a Restricted Party Clause naming AvaloniaUI OÜ). The ADR records the licence text; it is not legal advice.
- [ ] **CI on Windows.** Open the latest `ci` run and confirm the `build-test (windows-latest)` job is green and that the test count equals the Ubuntu job.
- [ ] **Licence of `Microsoft.VisualStudio.LanguageServer.Protocol`.** The package nuspec carries no licence expression; read the licence on nuget.org before prompt 22 references it.
