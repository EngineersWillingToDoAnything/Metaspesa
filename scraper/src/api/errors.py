# pyright: strict
from fastapi import Request
from fastapi_problem_details import ProblemResponse


async def not_implemented(request: Request, error: Exception) -> ProblemResponse:
    return ProblemResponse(
        status=501,
        detail=str(error),
        instance=request.url.path,
    )


async def market_not_configured(request: Request, error: Exception) -> ProblemResponse:
    return ProblemResponse(
        status=404,
        detail=str(error),
        instance=request.url.path,
    )


async def category_not_found(request: Request, error: Exception) -> ProblemResponse:
    return ProblemResponse(
        status=404,
        detail=str(error),
        instance=request.url.path,
    )


async def unexpected_error(request: Request, _error: Exception) -> ProblemResponse:
    # The library's default handler includes the exception message in its detail.
    return ProblemResponse(
        status=500,
        detail="An unexpected error occurred.",
        instance=request.url.path,
    )
