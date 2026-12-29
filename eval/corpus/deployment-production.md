# Deploying to production

Production deployments run from the release pipeline. Nobody deploys from a workstation.

## Window

Production deployments are allowed Monday to Thursday between 09:00 and 15:00 UTC. A Friday deployment needs approval from the engineering director.

## Rollout

The pipeline sends 5 percent of traffic to the new version for 20 minutes, then 50 percent for 20 minutes, then everything. An increase in the error rate above 1 percent stops the rollout automatically.

## Rolling back

Run the `rollback` job in the same pipeline and pick the previous release number. The job switches traffic back in about two minutes and does not touch the database.

## Approval

Each production release needs one approval from an engineer who did not write the change.
