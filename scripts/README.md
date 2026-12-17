# Verification scripts

Run `bash scripts/verify.sh` for in-memory HTTP checks, including JWT validation and role policies. Run `bash scripts/verify-sql-docker.sh` to run the same checks against disposable SQL Server and verify persistence after restart. Both harnesses generate ephemeral development credentials and use synthetic data. See the [project README](../README.md#verify) for requirements.
