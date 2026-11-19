import json

import pytest
from fastapi import Request

from api.errors import not_implemented, unexpected_error


@pytest.fixture
def observation_request() -> Request:
    return Request(
        {
            "type": "http",
            "method": "GET",
            "scheme": "http",
            "path": "/api/v1/markets/Alcampo/observations",
            "query_string": b"postal_code=38320",
            "headers": [],
        }
    )


async def test_not_implemented_returns_problem_with_error_detail(
    observation_request: Request,
):
    # Arrange
    error = NotImplementedError("Raw market extraction is not implemented yet")

    # Act
    response = await not_implemented(observation_request, error)

    # Assert
    assert (
        response.status_code,
        response.headers["content-type"],
        json.loads(bytes(response.body)),
    ) == (
        501,
        "application/problem+json",
        {
            "type": "about:blank",
            "title": "Not Implemented",
            "status": 501,
            "detail": str(error),
            "instance": observation_request.url.path,
        },
    )


@pytest.mark.parametrize(
    "error",
    [RuntimeError("password=private-password"), ValueError("token=private-token")],
)
async def test_unexpected_error_returns_generic_problem_without_exception_details(
    observation_request: Request, error: Exception
):
    # Arrange
    expected_detail = "An unexpected error occurred."

    # Act
    response = await unexpected_error(observation_request, error)

    # Assert
    assert (
        response.status_code,
        response.headers["content-type"],
        json.loads(bytes(response.body)),
    ) == (
        500,
        "application/problem+json",
        {
            "type": "about:blank",
            "title": "Internal Server Error",
            "status": 500,
            "detail": expected_detail,
            "instance": observation_request.url.path,
        },
    )
