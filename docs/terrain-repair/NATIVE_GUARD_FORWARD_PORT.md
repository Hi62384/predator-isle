# Native check launcher guard forward-port

The previously exercised generic native guard and its standalone tests from 61cd5d8 are restored on the current main launcher. Current scene modes, renderer arguments, isolated ocean phases, memory/deadline policies, and production shutdown-marker requirements remain. Optional Linux native stack capture is retained, including bounded observer completion. The existing exact certificate-store exception remains the only exemption carried from the old guard.

Every launched native mode records before/after input identity, actual exit status, join/drain state, engine log and diagnostic verdict. Failure to join prevents the next native launch. Existing runtime fixtures and semantic checks are unchanged. The shared throughput input inventory intentionally does not certify imported art or transient changes between snapshots. The generic before/after policy guards an existing regular override.cfg without altering the standalone throughput benchmark's prohibition.

Targeted Linux/Windows standalone guard CI and ordinary native/rendered regressions must pass before merge. This is a source forward-port, not a current native test result. No blob or Item Studio source changed.
