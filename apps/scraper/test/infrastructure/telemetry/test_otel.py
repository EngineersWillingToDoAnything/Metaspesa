import logging
from contextlib import ExitStack
from unittest.mock import Mock

import pytest
from opentelemetry.sdk.logs.export import InMemoryLogRecordExporter

from infrastructure.telemetry import otel


@pytest.mark.parametrize("endpoint", [None, "", "   "])
def test_unconfigured_telemetry_works_without_constructing_exporters(
    monkeypatch, endpoint
):
    def forbid_exporter(*args, **kwargs):
        raise AssertionError("Unconfigured telemetry must not create an exporter")

    monkeypatch.setattr(otel, "OTLPSpanExporter", forbid_exporter)
    monkeypatch.setattr(otel, "OTLPMetricExporter", forbid_exporter)
    monkeypatch.setattr(otel, "OTLPLogExporter", forbid_exporter)

    otel.setup_telemetry(endpoint)


def test_configured_endpoint_is_normalized_before_exporter_creation(monkeypatch):
    def observe_endpoint(*, endpoint):
        # Stop at the transport boundary, before registering global SDK providers.
        raise RuntimeError(endpoint)

    monkeypatch.setattr(otel, "OTLPSpanExporter", observe_endpoint)

    with pytest.raises(RuntimeError, match=r"^https://alloy:4317$"):
        otel.setup_telemetry(" https://alloy:4317 ")


def test_configured_telemetry_exports_standard_library_logs(monkeypatch):
    exporter = InMemoryLogRecordExporter()
    set_logger_provider = Mock()
    root_logger = logging.getLogger()

    with ExitStack() as cleanup, monkeypatch.context() as patch:
        patch.setattr(root_logger, "handlers", root_logger.handlers.copy())
        patch.setattr(
            otel.trace, "set_tracer_provider", lambda p: cleanup.callback(p.shutdown)
        )
        patch.setattr(
            otel.metrics, "set_meter_provider", lambda p: cleanup.callback(p.shutdown)
        )
        patch.setattr(otel, "set_logger_provider", set_logger_provider)
        patch.setattr(otel, "OTLPLogExporter", lambda **kwargs: exporter)

        otel.setup_telemetry("http://localhost:4317")
        (logger_provider,) = set_logger_provider.call_args.args
        cleanup.callback(logger_provider.shutdown)
        logging.getLogger(__name__).warning("Scraper telemetry test")
        logger_provider.force_flush()

        assert [log.log_record.body for log in exporter.get_finished_logs()] == [
            "Scraper telemetry test"
        ]
