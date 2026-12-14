Hotel Booking Service

ASP.NET Core Web API for hotel search, booking creation, booking retrieval, and cancellation.

Endpoints:
- GET /hotels
- POST /bookings
- GET /bookings/{bookingId}
- POST /bookings/{bookingId}/cancel

Security and compliance:
- PCI DSS, PII masking, tokenisation boundaries enforced in code structure and logging.
- Sensitive values are never logged.
- Database credentials are resolved from AWS Secrets Manager first, then environment variables.

Runtime:
- .NET 8
- PostgreSQL
- HTTP on port 8080

Configuration:
- SECRET_NAME for AWS Secrets Manager secret name
- POSTGRESQL_HOST
- POSTGRESQL_PORT
- POSTGRESQL_DATABASE
- POSTGRESQL_USERNAME
- POSTGRESQL_PASSWORD