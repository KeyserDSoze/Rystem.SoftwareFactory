# Specialist consultations and director research

An editorial profile can name independent consultant roles and permit a
bounded number of director research requests. The user reviews each public
query before sending it and approves evidence before the director uses it.

## Acceptance criteria

- Consultations use configured role routes and persist each response.
- A director request pauses the run and Autopilot until a human resolves it.
- Search sends only the edited query to a configured provider.
- Approved evidence is project-scoped and available to the resumed director.
- Invalid, repeated and over-budget requests cannot advance the run.
