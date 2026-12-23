# Only for Infracost (.github/workflows/infracost.yml): it reads the Terraform code without signing in to Azure and
# needs the files the variables point to. These are the test fixtures, public keys only; no real value is here.
subscription_id        = "00000000-0000-0000-0000-000000000000"
admin_username         = "deploy"
deploy_public_key_file = "tests/fixtures/deploy.pub"
backup_recipient_file  = "tests/fixtures/recipient.txt"
fetch_public_key_file  = "tests/fixtures/fetch.pub"
# The regular price: an upper bound, since the workflow makes a Spot VM by default.
spot = false
