# Local development

A new laptop should be ready to run a service within an hour.

## Setup

Clone the repository and run `./dev up`. The script starts PostgreSQL, Redis and RabbitMQ in containers and loads sample data.

## Ports

`orders-api` listens on 7101, `routing-engine` on 7102 and `tracking-api` on 7103.

## Common problems

If `./dev up` ends with exit code 78, the container engine has less than 6 GB of memory. Raise the limit and run the script again.

## Sample data

Sample data is invented. Copying production data to a laptop is forbidden, even when it is anonymised.
