# Part safety & hazard communication — decision brief

**Proposed only • US federal general industry • not a certification of compliance**

**Decision requested:** Should every new Part require an explicit applicability assessment before activation, and should hazardous Parts require approved safety information before applicable operations? Recommend yes, with a planned review of existing inventory before enforcement. This is an ERP policy choice, not an OSHA requirement to gate every SKU.

## What users would see

A Safety & Hazard Communication tab in both clients, plus a read-only safety summary and current SDS link from a Part or exact scan. Keep safety access separate from inventory edit, posting and approval permissions. A scan identifies a Part; neither a barcode nor a dangerous-goods code decides its hazards. Never treat today's barcode selectability flag as safety clearance.

| Area | Proposed record and behavior |
|---|---|
| Applicability | Unassessed by default; nonhazardous, hazardous, or exempt with supporting evidence, scope, assessor and date. Distinguish labeling exceptions from full exclusions. Record substance/mixture, company role, site, product/formulation and supplier. If several products share a Part, identify the correct one before showing a definitive label. |
| Product identity | Cross-reference the chemical inventory, label and Safety Data Sheet (SDS) using the same product identifier. Preserve supplier identifiers, document source, revision date, language, receipt date and prior versions. |
| Classification | Record each applicable hazard class and category, source and review. Use the approved classification to check the applicable Appendix C signal word, pictograms, hazard and precautionary statements, precedence rules and supplemental information. Keep full wording, not just codes. Do not infer classification from free text. |
| Shipped containers | For standard covered shipments, include product identifier, applicable signal word, hazard statements, pictograms, precautionary statements and responsible party's name, US address and US telephone number under the updated rule. Support English and optional additional languages. Review small containers, bulk shipments and other exceptions separately; do not silently truncate. Transport labeling is separate. |
| Workplace containers | Support the applicable shipped-label elements under (f)(6)(i), or an approved workplace alternative under (f)(6)(ii) with product identifier and general hazard information backed by immediately available specific hazard information. Do not substitute a QR code alone. Record site-specific exceptions and justification. |
| Employee access | Make the applicable SDS immediately accessible in each work area during every shift, including when posting is blocked. Provide a tested outage fallback such as accessible paper copies. A login-only ERP screen is not sufficient if it creates an access barrier. |

## Review and release safeguards

- Separate draft, approved and superseded revisions. Retain the source SDS, reviewer, effective date, change reason, and label version used. Flag significant new hazard information for timely reassessment; distinguish label and SDS update obligations by role. Never silently overwrite issued information.
- **Ruling proposed:** bind approval to product and safety revision, not every Part version — a barcode correction alone should not revoke approval — an incorrect identity match could expose workers to the wrong instructions. A clone starts unassessed and never inherits approval.
- Keep access to historical safety information for stock still in use. Assess existing Active Parts before enabling enforcement; never silently mark them safe. Keep the accounting and costing readiness checks independent.
- First release recommendation: assessment, SDS access, approval history and separate workplace/shipped previews. Validate actual printed size, legibility, color, durability and special packaging with safety staff before enabling production printing. Site programs, training, SDS distribution and state-plan obligations require separate operational review.

## Acceptance examples

1. An unassessed clone cannot activate under the proposed gate. A reviewer can document a valid exemption without inventing an SDS.
2. A hazardous Part with a mismatched product identifier cannot release a label. A scan with ambiguous suppliers prompts for the product rather than choosing an SDS arbitrarily.
3. Changing only a barcode preserves the approved safety revision. A changed formulation requires reassessment. A worker can obtain the correct SDS during a simulated outage.
4. A workplace alternative cannot be issued as a shipped label. Missing required wording or an unsupported package prevents release and identifies the reason.

## Federal references for safety review

- [29 CFR 1910.1200](https://www.osha.gov/laws-regs/regulations/standardnumber/1910/1910.1200): scope (b), classification (d), written program (e), labeling (f), SDS (g), training (h), transition (j).
- [Appendix C — allocation of label elements](https://www.osha.gov/laws-regs/regulations/standardnumber/1910/1910.1200AppC) and [Appendix D — SDS](https://www.osha.gov/laws-regs/regulations/standardnumber/1910/1910.1200AppD).
- [OSHA extension](https://www.osha.gov/hazcom/rulemaking/extension) and [2026 Q&A](https://www.osha.gov/sites/default/files/HCS_Q-and-As_2026.pdf): track the applicable rule version and effective dates by role and substance versus mixture. Recheck the applicable jurisdiction and current transition dates before deployment.
