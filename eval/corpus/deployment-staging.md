# Deploying to staging

Staging deployments run from the main branch without a manual step.

## Window

Staging deployments are allowed at any time, except while the weekly load test runs on Wednesday between 18:00 and 20:00 UTC.

## Rollout

The pipeline replaces all staging instances at once. There is no gradual traffic shift, so expect about 30 seconds of failed requests.

## Rolling back

Revert the commit on the main branch and let the pipeline run again. Staging has no separate rollback job.

## Approval

Staging releases need no approval beyond the normal pull request review.
