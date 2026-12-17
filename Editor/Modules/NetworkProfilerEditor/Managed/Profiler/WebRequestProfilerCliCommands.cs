// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Collections.Generic;
using System.Globalization;
using Unity.Scripting.LifecycleManagement;
using UnityEditorInternal;

namespace UnityEditor.Networking
{
    // The webrequest.* command surface, for reading a capture without the Profiler window.
    //
    // Not attributed yet: Pipeline's [CliCommand] is not reachable from a built-in module until it
    // lands in the engine. The names are consts so that adding the attribute cannot spell a command
    // differently from what the tests already pin.
    static class WebRequestProfilerCliCommands
    {
        public const string StatusCommand = "webrequest.status";
        public const string ListCommand = "webrequest.list";
        public const string GetCommand = "webrequest.get";
        public const string BodyCommand = "webrequest.body";
        public const string SummaryCommand = "webrequest.summary";

        public const string StatusDescription =
            "Report whether web requests are being captured, what target from, and how much is in the buffer";
        public const string ListDescription =
            "List the captured web requests, one row per request, merged across every frame in the buffer";
        public const string GetDescription =
            "Report the headers, per-phase timings and body metadata of one request, or of several given as comma-separated ids. Credential header values are left out unless includeCredentials is set";
        public const string BodyDescription =
            "Return one request's captured request or response body";
        public const string SummaryDescription =
            "Report counts by host and status, duration percentiles, byte totals, the slowest requests and every failure";

        const int k_DefaultLimit = 100;
        const int k_DefaultSlowest = 5;
        const int k_MaxGetIds = 50;

        // Wire names for the seven marks, in the order availableMarks carries their bits. Deliberately
        // not the stylesheet modifiers the view uses: those are a CSS contract.
        [NoAutoStaticsCleanup] // fixed compile-time list of phase names
        static readonly string[] k_PhaseNames =
        {
            "queueing",
            "dnsLookup",
            "initialConnection",
            "tls",
            "requestSent",
            "waitingForResponse",
            "contentDownload",
        };

        public static object Status()
        {
            var status = WebRequestProfilerQuery.ReadStatus();
            var warnings = new List<string>();

            // A player's capture follows Record; the Editor's own flag only gates Editor targets.
            if (status.targetIsEditor && !status.profilerEnabled)
            {
                warnings.Add("The profiler is off, so nothing is being captured. Capture is gated on "
                    + "this and not on the Profiler window being open.");
            }
            else if (!status.targetIsEditor && !status.recording)
            {
                warnings.Add("Recording is off, so the connected player is not capturing anything.");
            }

            if (status.frameCount == 0)
                warnings.Add("The frame buffer is empty. Record, or load a capture, before querying.");
            else if (status.requestCount == 0)
            {
                warnings.Add("The buffer holds frames but no web requests. The recording may have "
                    + "started after they ran, or the target may not issue any.");
            }

            warnings.AddRange(LossWarnings(status.evictedCount, status.dropCoverage, status.droppedCount));

            return new WebRequestStatusResponse
            {
                profilerEnabled = status.profilerEnabled,
                recording = status.recording,
                profileEditor = status.profileEditor,
                deepProfiling = status.deepProfiling,
                target = new WebRequestTargetResponse
                {
                    id = status.targetId,
                    name = status.targetName,
                    isEditor = status.targetIsEditor,
                },
                frames = new WebRequestFrameRangeResponse
                {
                    first = status.firstFrame,
                    last = status.lastFrame,
                    count = status.frameCount,
                },
                requestCount = status.requestCount,
                inFlightCount = status.inFlightCount,
                evictedRequests = status.evictedCount,
                droppedRequests = status.dropCoverage == WebRequestProfilerDropCoverage.None
                    ? (int?)null
                    : status.droppedCount,
                httpClientSourcePresent = status.httpClientSourcePresent,
                warnings = warnings,
            };
        }

        // minDuration is in milliseconds, and limit of zero or less returns every match.
        public static object List(string url = null, string status = null, string state = null,
            string method = null, double minDuration = 0, string source = null, string frames = null,
            int limit = k_DefaultLimit)
        {
            return ListFrom(WebRequestProfilerQuery.SyncedLog(), url, status, state, method,
                minDuration, source, frames, limit);
        }

        // The log is a parameter from here down so the tests can drive the whole command surface off a
        // hand-built capture: the states that matter most - an unmeasured byte count, a frame already
        // evicted - cannot be produced by recording real requests.
        internal static object ListFrom(WebRequestProfilerCaptureLog log, string url = null,
            string status = null, string state = null, string method = null, double minDuration = 0,
            string source = null, string frames = null, int limit = k_DefaultLimit)
        {
            if (!TryBuildFilter(url, status, state, method, minDuration, source, frames,
                out var filter, out var error))
                return error;

            var matched = WebRequestProfilerQuery.Select(log, filter);
            var returned = limit > 0 && matched.Count > limit ? limit : matched.Count;

            var rows = new List<WebRequestRowResponse>(returned);
            for (var i = 0; i < returned; ++i)
                rows.Add(ToRow(matched[i]));

            return new WebRequestListResponse
            {
                matched = matched.Count,
                returned = returned,
                truncated = returned < matched.Count,
                evicted = log.Evicted.count,
                requests = rows,
            };
        }

        public static object Get(string id, bool includeCredentials = false)
        {
            return GetFrom(WebRequestProfilerQuery.SyncedLog(), id, includeCredentials, ProfilerDriver.enabled);
        }

        // A comma means a list, even of one id, so the shape never depends on the count.
        internal static object GetFrom(WebRequestProfilerCaptureLog log, string id, bool includeCredentials = false,
            bool recording = true)
        {
            if (id != null && id.IndexOf(',') >= 0)
                return GetManyFrom(log, id, includeCredentials, recording);

            if (!TryParseRequestId(id, out var requestId, out var error))
                return error;

            var record = WebRequestProfilerQuery.Find(log, requestId);
            if (record == null)
                return NotFound(requestId);

            return ToDetail(log, record, includeCredentials, recording);
        }

        static object GetManyFrom(WebRequestProfilerCaptureLog log, string ids, bool includeCredentials, bool recording)
        {
            var requestIds = new List<ulong>();
            foreach (var part in ids.Split(','))
            {
                if (part.Trim().Length == 0)
                    continue;
                if (!TryParseRequestId(part, out var requestId, out var error))
                    return error;
                if (!requestIds.Contains(requestId))
                    requestIds.Add(requestId);
            }

            if (requestIds.Count == 0)
            {
                return Error($"'{ids}' holds no request ids.",
                    "Request ids are the requestId values webrequest.list reports.");
            }
            if (requestIds.Count > k_MaxGetIds)
                return Error($"{requestIds.Count} request ids asked for at once, more than {k_MaxGetIds}.",
                    "Narrow the set with webrequest.list filters, or ask in several calls.");

            var response = new WebRequestDetailListResponse
            {
                requests = new List<WebRequestDetailResponse>(requestIds.Count),
                missing = new List<ulong>(),
            };
            foreach (var requestId in requestIds)
            {
                var record = WebRequestProfilerQuery.Find(log, requestId);
                if (record == null)
                    response.missing.Add(requestId);
                else
                    response.requests.Add(ToDetail(log, record, includeCredentials, recording));
            }

            return response;
        }

        static WebRequestDetailResponse ToDetail(WebRequestProfilerCaptureLog log, WebRequestProfilerRecord record,
            bool includeCredentials, bool recording)
        {
            var stopped = log.StoppedMidRequest(record, recording);
            var detail = Fill(new WebRequestDetailResponse(), record);
            detail.headers = ToHeaders(record.headers, includeCredentials);
            detail.timings = ToTimings(record);
            detail.bodies = new WebRequestBodiesResponse
            {
                request = FillBodyMeta(new WebRequestBodyMetaResponse(), record, record.requestBody, stopped),
                response = FillBodyMeta(new WebRequestBodyMetaResponse(), record, record.responseBody, stopped),
            };

            return detail;
        }

        // maxBytes of zero or less returns everything the capture kept.
        public static object Body(string id, string kind = "response", int maxBytes = 0,
            string encoding = "text")
        {
            return BodyFrom(WebRequestProfilerQuery.SyncedLog(), id, kind, maxBytes, encoding, ProfilerDriver.enabled);
        }

        internal static object BodyFrom(WebRequestProfilerCaptureLog log, string id,
            string kind = "response", int maxBytes = 0, string encoding = "text", bool recording = true)
        {
            if (!TryParseRequestId(id, out var requestId, out var error))
                return error;

            if (!TryParseBodyKind(kind, out var bodyKind, out error))
                return error;

            if (!TryParseEncoding(encoding, out var encodingName, out error))
                return error;

            var record = WebRequestProfilerQuery.Find(log, requestId);
            if (record == null)
                return NotFound(requestId);

            var body = bodyKind == WebRequestProfilerBodyKind.Request
                ? record.requestBody
                : record.responseBody;

            var response = FillBodyMeta(new WebRequestBodyResponse(), record, body,
                log.StoppedMidRequest(record, recording));
            response.requestId = requestId;
            response.kind = bodyKind == WebRequestProfilerBodyKind.Request ? "request" : "response";
            response.encoding = encodingName;

            // The metadata already carries why there is nothing to return.
            if (!response.available)
                return response;

            byte[] bytes = null;
            if (record.completedFrame >= 0)
            {
                WebRequestProfilerFrameReader.TryReadBodyBytes(record.completedFrame, requestId,
                    bodyKind, out bytes, out _);
            }

            if (bytes != null)
            {
                response.readFrom = "frame";

                if (encodingName == "text")
                {
                    FillFrameText(response, bytes, body.contentType, maxBytes);
                    return response;
                }

                var complete = maxBytes <= 0 || bytes.Length <= maxBytes;
                if (!complete)
                    Array.Resize(ref bytes, maxBytes);

                response.body = Encode(bytes, encodingName, body.contentType);
                response.returnedLength = bytes.Length;
                response.returnedComplete = complete;
                return response;
            }

            if (encodingName != "text")
            {
                return Error($"Frame {record.completedFrame}, which request {requestId}'s body was "
                    + "captured on, has left the profiler buffer, so its exact bytes cannot be read.",
                    "Use --encoding text to fall back to the decoded text the capture kept.");
            }

            response.readFrom = "mergedCapture";
            FillCappedText(response, body.text ?? string.Empty, maxBytes);
            return response;
        }

        internal static void FillFrameText(WebRequestBodyResponse response, byte[] bytes, string contentType,
            int maxBytes)
        {
            var complete = maxBytes <= 0 || bytes.Length <= maxBytes;
            response.body = WebRequestProfilerFrameReader.DecodeBodyPrefix(bytes, complete ? 0 : maxBytes,
                contentType, out var used);
            response.returnedLength = used;
            response.returnedComplete = complete;
        }

        internal static void FillCappedText(WebRequestBodyResponse response, string text, int maxBytes)
        {
            var length = Utf8Prefix(text, maxBytes, out var end);
            var complete = end == text.Length;

            response.body = complete ? text : text.Substring(0, end);
            response.returnedLength = length;
            response.returnedComplete = complete;
        }

        // The longest prefix of text that fits maxBytes as UTF-8 without splitting a character.
        static int Utf8Prefix(string text, int maxBytes, out int end)
        {
            var length = 0;
            end = 0;
            while (end < text.Length)
            {
                var c = text[end];
                var chars = char.IsSurrogatePair(text, end) ? 2 : 1;
                var size = chars == 2 ? 4 : c < 0x80 ? 1 : c < 0x800 ? 2 : 3;
                if (maxBytes > 0 && length + size > maxBytes)
                    break;

                length += size;
                end += chars;
            }

            return length;
        }

        public static object Summary(int slowest = k_DefaultSlowest)
        {
            return SummaryFrom(WebRequestProfilerQuery.SyncedLog(), slowest);
        }

        internal static object SummaryFrom(WebRequestProfilerCaptureLog log,
            int slowest = k_DefaultSlowest)
        {
            var records = WebRequestProfilerQuery.Select(log, new WebRequestProfilerFilter());
            var summary = WebRequestProfilerQuery.Summarize(records, slowest);
            var evicted = log.Evicted;

            return new WebRequestSummaryResponse
            {
                total = summary.total + evicted.count,
                retained = summary.total,
                evicted = new WebRequestEvictedResponse
                {
                    count = evicted.count,
                    completed = evicted.completed,
                    errors = evicted.errors,
                    inFlight = evicted.pending,
                },
                inFlight = summary.inFlight,
                completed = summary.completed,
                failed = summary.failed,
                hosts = ToGroupCounts(summary.hosts),
                statuses = ToGroupCounts(summary.statuses),
                durations = new WebRequestDurationStatsResponse
                {
                    samples = summary.durationSamples,
                    p50Ms = summary.durationSamples > 0 ? ToMilliseconds(summary.p50DurationNs) : (double?)null,
                    p95Ms = summary.durationSamples > 0 ? ToMilliseconds(summary.p95DurationNs) : (double?)null,
                },
                bytes = new WebRequestByteTotalsResponse
                {
                    downloaded = summary.bytesDownloaded + evicted.bytesDown,
                    uploaded = summary.bytesUploaded + evicted.bytesUp,
                    downloadedIsLowerBound = summary.anyUnmeasuredDownload || evicted.unmeasuredDown,
                    uploadedIsLowerBound = summary.anyUnmeasuredUpload || evicted.unmeasuredUp,
                },
                slowest = ToRows(summary.slowest),
                failures = ToRows(summary.failures),
                warnings = LossWarnings(evicted.count, log.DroppedRequestsCoverage, log.DroppedRequests),
            };
        }

        static List<string> LossWarnings(int evicted, WebRequestProfilerDropCoverage dropCoverage, int dropped)
        {
            var warnings = new List<string>();

            if (evicted > 0)
            {
                warnings.Add($"{evicted} older requests are no longer listed. Summary totals and bytes "
                    + "still count them; list, get, percentiles, hosts, statuses and slowest do not.");
            }

            if (dropCoverage != WebRequestProfilerDropCoverage.None && dropped > 0)
                warnings.Add(WebRequestDetailsViewController.DropNote(dropCoverage, dropped));

            return warnings;
        }

        static WebRequestRowResponse ToRow(WebRequestProfilerRecord record)
        {
            return Fill(new WebRequestRowResponse(), record);
        }

        static List<WebRequestRowResponse> ToRows(List<WebRequestProfilerRecord> records)
        {
            var rows = new List<WebRequestRowResponse>(records.Count);
            foreach (var record in records)
                rows.Add(ToRow(record));

            return rows;
        }

        // Shared with the detail response, which is this row plus headers, timings and bodies.
        static T Fill<T>(T row, WebRequestProfilerRecord record) where T : WebRequestRowResponse
        {
            row.requestId = record.requestId;
            row.captureIndex = record.captureIndex;
            row.url = record.url;
            row.method = record.method;
            row.state = StateName(record.state);
            row.statusCode = record.statusCode != 0 ? (int?)record.statusCode : null;
            row.source = SourceName(record.source);
            row.contentType = NullIfEmpty(record.contentType);
            row.durationNs = record.durationNs;
            row.durationMs = ToMilliseconds(record.durationNs);
            row.bytesDownloaded = WebRequestProfilerFormatting.HasMeasuredDownload(record)
                ? record.bytesDownloaded
                : (ulong?)null;
            row.bytesUploaded = WebRequestProfilerFormatting.HasMeasuredUpload(record)
                ? record.bytesUploaded
                : (ulong?)null;
            row.firstSeenFrame = NullIfUnseen(record.firstSeenFrame);
            row.lastSeenFrame = NullIfUnseen(record.lastSeenFrame);
            row.completedFrame = NullIfUnseen(record.completedFrame);

            return row;
        }

        static WebRequestHeadersResponse ToHeaders(List<WebRequestProfilerHeader> headers, bool includeCredentials)
        {
            if (headers == null)
                return null;

            var grouped = new WebRequestHeadersResponse
            {
                request = new List<WebRequestHeaderResponse>(),
                response = new List<WebRequestHeaderResponse>(),
                requestWire = new List<WebRequestHeaderResponse>(),
            };

            foreach (var header in headers)
            {
                var redacted = header.isCredential && !includeCredentials;
                var entry = new WebRequestHeaderResponse
                {
                    name = header.name,
                    value = redacted ? null : header.value,
                    credential = header.isCredential,
                    redacted = redacted,
                    truncated = header.truncated,
                };

                switch (header.kind)
                {
                    case WebRequestProfilerHeaderKind.Request:
                        grouped.request.Add(entry);
                        break;
                    case WebRequestProfilerHeaderKind.RequestWire:
                        grouped.requestWire.Add(entry);
                        break;
                    default:
                        grouped.response.Add(entry);
                        break;
                }
            }

            return grouped;
        }

        static WebRequestTimingsResponse ToTimings(WebRequestProfilerRecord record)
        {
            if (!record.hasTimings)
                return null;

            var timings = record.timings;
            var marks = new[]
            {
                timings.queuedUsec,
                timings.nameLookupUsec,
                timings.connectUsec,
                timings.tlsHandshakeUsec,
                timings.preTransferUsec,
                timings.startTransferUsec,
                timings.totalUsec,
            };
            var spans = WebRequestDetailsViewController.ComputePhaseSpans(marks, timings.availableMarks);

            var phases = new List<WebRequestPhaseResponse>(spans.Length);
            for (var i = 0; i < spans.Length; ++i)
            {
                var span = spans[i];
                var phase = new WebRequestPhaseResponse { name = k_PhaseNames[i] };

                if (span.unavailable)
                    phase.absent = "unmeasured";
                else if (span.skipped)
                    phase.absent = "skipped";
                else
                {
                    phase.startMs = span.startUsec / 1000.0;
                    phase.elapsedMs = span.elapsedUsec / 1000.0;
                }

                phases.Add(phase);
            }

            return new WebRequestTimingsResponse
            {
                totalMs = timings.totalUsec / 1000.0,
                phases = phases,
            };
        }

        static T FillBodyMeta<T>(T meta, WebRequestProfilerRecord record,
            in WebRequestProfilerBody body, bool stoppedMidRequest) where T : WebRequestBodyMetaResponse
        {
            var state = WebRequestDetailsViewController.ClassifyBody(record, body, stoppedMidRequest);

            meta.available = state == WebRequestDetailsViewController.BodyState.Text;
            meta.totalLength = body.totalLength;
            meta.capturedLength = body.capturedLength;
            meta.truncated = body.IsTruncated;
            meta.binary = body.IsBinary;
            meta.contentType = NullIfEmpty(body.contentType);
            meta.charset = WebRequestProfilerFrameReader.CharsetOf(body.contentType);

            if (!meta.available)
            {
                meta.absent = AbsenceName(state);
                meta.absentDescription = WebRequestDetailsViewController.BodyStatusText(state, body);
            }

            return meta;
        }

        static List<WebRequestGroupCountResponse> ToGroupCounts(List<WebRequestProfilerGroupCount> counts)
        {
            var response = new List<WebRequestGroupCountResponse>(counts.Count);
            foreach (var count in counts)
                response.Add(new WebRequestGroupCountResponse { name = count.name, count = count.count });

            return response;
        }

        static bool TryBuildFilter(string url, string status, string state, string method,
            double minDurationMs, string source, string frames,
            out WebRequestProfilerFilter filter, out WebRequestErrorResponse error)
        {
            filter = new WebRequestProfilerFilter
            {
                urlPattern = NullIfEmpty(url?.Trim()),
                method = NullIfEmpty(method?.Trim()),
                minDurationNs = minDurationMs > 0 ? (ulong)(minDurationMs * 1_000_000.0) : 0,
            };

            if (!TryApplyStatus(status, filter, out error))
                return false;

            if (!TryApplyState(state, filter, out error))
                return false;

            if (!TryApplySource(source, filter, out error))
                return false;

            return TryApplyFrameRange(frames, filter, out error);
        }

        static bool TryApplyStatus(string status, WebRequestProfilerFilter filter,
            out WebRequestErrorResponse error)
        {
            error = null;

            var value = Normalize(status);
            if (value == null)
                return true;

            if (value == "failed")
            {
                filter.failedOnly = true;
                return true;
            }

            if (value.Length == 3 && value[1] == 'x' && value[2] == 'x'
                && value[0] >= '1' && value[0] <= '5')
            {
                filter.statusClass = value[0] - '0';
                return true;
            }

            if (ushort.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var code)
                && code >= 100 && code <= 599)
            {
                filter.statusCode = code;
                return true;
            }

            error = Error($"Unknown --status '{status}'.",
                "Use failed, a class such as 4xx, or an exact code such as 404.");
            return false;
        }

        static bool TryApplyState(string state, WebRequestProfilerFilter filter,
            out WebRequestErrorResponse error)
        {
            error = null;

            var value = Normalize(state);
            if (value == null)
                return true;

            switch (value)
            {
                case "inflight":
                    filter.state = WebRequestProfilerState.InFlight;
                    return true;
                case "completed":
                    filter.state = WebRequestProfilerState.Completed;
                    return true;
                case "failed":
                    filter.state = WebRequestProfilerState.Failed;
                    return true;
            }

            error = Error($"Unknown --state '{state}'.", "Use inFlight, completed or failed.");
            return false;
        }

        static bool TryApplySource(string source, WebRequestProfilerFilter filter,
            out WebRequestErrorResponse error)
        {
            error = null;

            var value = Normalize(source);
            if (value == null)
                return true;

            switch (value)
            {
                case "uwr":
                case "unitywebrequest":
                    filter.source = WebRequestProfilerSource.UnityWebRequest;
                    return true;
                case "httpclient":
                    filter.source = WebRequestProfilerSource.HttpClient;
                    return true;
            }

            error = Error($"Unknown --source '{source}'.", "Use unityWebRequest or httpClient.");
            return false;
        }

        static bool TryApplyFrameRange(string frames, WebRequestProfilerFilter filter,
            out WebRequestErrorResponse error)
        {
            error = null;

            if (string.IsNullOrWhiteSpace(frames))
                return true;

            var text = frames.Trim();
            var separator = text.IndexOf("..", StringComparison.Ordinal);

            if (separator < 0)
            {
                // A bare index is the one-frame range, which is what scrubbing to a spike asks about.
                if (!TryParseFrame(text, out var single))
                {
                    error = FrameRangeError(frames);
                    return false;
                }

                filter.frameFrom = single;
                filter.frameTo = single;
                return true;
            }

            var fromText = text.Substring(0, separator);
            var toText = text.Substring(separator + 2);

            if (fromText.Length > 0)
            {
                if (!TryParseFrame(fromText, out var from))
                {
                    error = FrameRangeError(frames);
                    return false;
                }

                filter.frameFrom = from;
            }

            if (toText.Length > 0)
            {
                if (!TryParseFrame(toText, out var to))
                {
                    error = FrameRangeError(frames);
                    return false;
                }

                filter.frameTo = to;
            }

            if (filter.frameTo < filter.frameFrom)
            {
                error = Error($"--frames '{frames}' ends before it starts.", null);
                return false;
            }

            return true;
        }

        static bool TryParseFrame(string text, out long frame)
        {
            return long.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out frame);
        }

        static WebRequestErrorResponse FrameRangeError(string frames)
        {
            return Error($"Could not read --frames '{frames}'.",
                "Use a range such as 120..300, an open end such as 120.. or ..300, or a single frame index.");
        }

        static bool TryParseRequestId(string id, out ulong requestId,
            out WebRequestErrorResponse error)
        {
            error = null;

            if (!string.IsNullOrWhiteSpace(id)
                && ulong.TryParse(id.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out requestId))
                return true;

            requestId = 0;
            error = Error($"'{id}' is not a request id.",
                "Request ids are the requestId values webrequest.list reports.");
            return false;
        }

        static bool TryParseBodyKind(string kind, out WebRequestProfilerBodyKind bodyKind,
            out WebRequestErrorResponse error)
        {
            error = null;
            bodyKind = WebRequestProfilerBodyKind.Response;

            var value = Normalize(kind);
            if (value == null || value == "response")
                return true;

            if (value == "request")
            {
                bodyKind = WebRequestProfilerBodyKind.Request;
                return true;
            }

            error = Error($"Unknown --kind '{kind}'.", "Use request or response.");
            return false;
        }

        static bool TryParseEncoding(string encoding, out string encodingName,
            out WebRequestErrorResponse error)
        {
            error = null;

            var value = Normalize(encoding);
            encodingName = value ?? "text";

            if (encodingName == "text" || encodingName == "base64" || encodingName == "hex")
                return true;

            error = Error($"Unknown --encoding '{encoding}'.", "Use text, base64 or hex.");
            return false;
        }

        internal static string Encode(byte[] bytes, string encodingName, string contentType)
        {
            switch (encodingName)
            {
                case "base64":
                    return Convert.ToBase64String(bytes);
                case "hex":
                    return ToHex(bytes);
                default:
                    return WebRequestProfilerFrameReader.DecodeBody(bytes, 0, (uint)bytes.Length, contentType);
            }
        }

        static string ToHex(byte[] bytes)
        {
            const string digits = "0123456789abcdef";

            var hex = new char[bytes.Length * 2];
            for (var i = 0; i < bytes.Length; ++i)
            {
                hex[i * 2] = digits[bytes[i] >> 4];
                hex[i * 2 + 1] = digits[bytes[i] & 0xF];
            }

            return new string(hex);
        }

        static string StateName(WebRequestProfilerState state)
        {
            switch (state)
            {
                case WebRequestProfilerState.InFlight:
                    return "inFlight";
                case WebRequestProfilerState.Failed:
                    return "failed";
                default:
                    return "completed";
            }
        }

        static string SourceName(WebRequestProfilerSource source)
        {
            return WebRequestProfilerQuery.IsHttpClient(source) ? "httpClient" : "unityWebRequest";
        }

        static string AbsenceName(WebRequestDetailsViewController.BodyState state)
        {
            switch (state)
            {
                case WebRequestDetailsViewController.BodyState.TransportCannotReport:
                    return "transportCannotReport";
                case WebRequestDetailsViewController.BodyState.NotCapturedForHttpClient:
                    return "notCapturedForHttpClient";
                case WebRequestDetailsViewController.BodyState.InFlight:
                    return "pendingCompletion";
                case WebRequestDetailsViewController.BodyState.StoppedMidRequest:
                    return "stoppedMidRequest";
                case WebRequestDetailsViewController.BodyState.NothingSent:
                    return "nothingSent";
                case WebRequestDetailsViewController.BodyState.CaptureOff:
                    return "captureDisabled";
                case WebRequestDetailsViewController.BodyState.Binary:
                    return "binary";
                case WebRequestDetailsViewController.BodyState.Empty:
                    return "empty";
                default:
                    return null;
            }
        }

        // Accepts the spellings a caller reaches for interchangeably: inFlight, in-flight, in_flight.
        static string Normalize(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;

            return value.Trim().Replace("-", string.Empty).Replace("_", string.Empty).ToLowerInvariant();
        }

        static string NullIfEmpty(string value)
        {
            return string.IsNullOrEmpty(value) ? null : value;
        }

        static long? NullIfUnseen(long frame)
        {
            return frame >= 0 ? frame : (long?)null;
        }

        static double ToMilliseconds(ulong nanoseconds)
        {
            return nanoseconds / 1_000_000.0;
        }

        static WebRequestErrorResponse NotFound(ulong requestId)
        {
            return Error($"No request {requestId} in the capture.",
                "The frames it was captured in may have been evicted from the buffer. "
                + "webrequest.list reports what is still readable.");
        }

        static WebRequestErrorResponse Error(string message, string hint)
        {
            return new WebRequestErrorResponse { error = message, hint = hint };
        }
    }
}
