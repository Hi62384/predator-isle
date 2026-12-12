# Construction contacts

Required assembly names establish coverage, not physical connection. A mesh can contain every expected component and still have floating handles or straps.

`ContactValidator.gd` checks explicitly declared root-local endpoints against actual transformed target triangles. Declare `intended_contacts` on the generated root as dictionaries containing:

- `id`: readable contact identifier;
- `point`: three root-local coordinates in metres;
- `target_path`: path from the root to the actual receiving MeshInstance3D;
- `max_gap_m`: bounded surface-distance tolerance, normally 1–3 mm for exposed joints.

The checker traverses parent transforms and computes nearest triangle distance. A missing target, non-finite point, or out-of-range tolerance is a failure. `tests/ContactValidatorTest.gd` verifies an exact surface contact and rejects an intentionally floating endpoint after non-uniform target scaling.

An embedded shaft may legitimately be farther from the receiver's outer surface. Such joints additionally need an explicitly sized receiving-volume overlap test or a declared surface contact at the socket mouth. Do not increase a generic tolerance to conceal a visibly detached endpoint.

Run contact checks at each exposed dimension's extrema, with relevant attachments enabled. These numerical checks supplement actual multi-angle native visual inspection; they do not certify real-world load-bearing or safety performance.

Coverage is recorded by family tests. The existence of this validator does not imply every catalog component has yet been annotated.
