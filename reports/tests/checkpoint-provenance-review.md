# Checkpoint provenance review

The reference checkpoint format includes response metadata and excludes
credentials and prompts. Factory now records the successful attempt's ID,
integration, configured model and provider type with a project squad
checkpoint. A fallback is attributed to the target that succeeded. Reuse
retains the original source. Existing checkpoints remain readable.

The backend tests exercise fallback, reuse and missing provenance. The browser
test checks both known and unknown sources. The usage ledger stores tokens,
duration and estimated cost separately on a best-effort basis.

Factory does not yet retain the reference journal's full request occurrence,
activity, writer and attempt trace. A usage record may be missing if its
storage failed. Real provider behavior and invoices require live validation.
