// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System.Collections.Generic;

namespace UnityEditor.Networking
{
    // What the webrequest.* commands return. The Pipeline server serializes whatever a command hands
    // back, so these types are the wire contract and their property names are the JSON field names.
    //
    // Nullable throughout where the capture distinguishes "nothing here" from zero: an unmeasured byte
    // count, an unreached timing mark and an in-flight request's status code all read as 0 in the raw
    // rows, and a reader that cannot tell them apart from a real zero draws the wrong conclusion. A
    // null here always means "the capture does not say", never "zero".
    class WebRequestRowResponse
    {
        public ulong requestId { get; set; }
        public int captureIndex { get; set; }
        public string url { get; set; }
        public string method { get; set; }
        public string state { get; set; }
        public int? statusCode { get; set; }
        public string source { get; set; }
        public string contentType { get; set; }
        public ulong durationNs { get; set; }
        public double durationMs { get; set; }
        public ulong? bytesDownloaded { get; set; }
        public ulong? bytesUploaded { get; set; }
        public long? firstSeenFrame { get; set; }
        public long? lastSeenFrame { get; set; }
        public long? completedFrame { get; set; }
    }

    sealed class WebRequestTargetResponse
    {
        public int id { get; set; }
        public string name { get; set; }
        public bool isEditor { get; set; }
    }

    sealed class WebRequestFrameRangeResponse
    {
        public long first { get; set; }
        public long last { get; set; }
        public int count { get; set; }
    }

    sealed class WebRequestStatusResponse
    {
        public bool profilerEnabled { get; set; }
        public bool recording { get; set; }
        public bool profileEditor { get; set; }
        public bool deepProfiling { get; set; }
        public WebRequestTargetResponse target { get; set; }
        public WebRequestFrameRangeResponse frames { get; set; }
        public int requestCount { get; set; }
        public int inFlightCount { get; set; }

        // Requests the log no longer lists, once it holds more than it keeps.
        public int evictedRequests { get; set; }

        // Requests that ran but were never captured. Null when the capture did not record the counter.
        public int? droppedRequests { get; set; }
        public bool httpClientSourcePresent { get; set; }

        // Only what is actually wrong, so an empty list means there is nothing to explain away.
        public List<string> warnings { get; set; }
    }

    sealed class WebRequestListResponse
    {
        public int matched { get; set; }
        public int returned { get; set; }
        public bool truncated { get; set; }

        // Requests no list can return any more, so matched only covers the ones still held.
        public int evicted { get; set; }
        public List<WebRequestRowResponse> requests { get; set; }
    }

    sealed class WebRequestHeaderResponse
    {
        public string name { get; set; }

        // Null when redacted: a credential's value is left out unless the caller asked for it.
        public string value { get; set; }
        public bool credential { get; set; }
        public bool redacted { get; set; }
        public bool truncated { get; set; }
    }

    sealed class WebRequestHeadersResponse
    {
        public List<WebRequestHeaderResponse> request { get; set; }
        public List<WebRequestHeaderResponse> response { get; set; }
        public List<WebRequestHeaderResponse> requestWire { get; set; }
    }

    sealed class WebRequestPhaseResponse
    {
        public string name { get; set; }
        public double? startMs { get; set; }
        public double? elapsedMs { get; set; }

        // Null once the phase was measured. "unmeasured" is a mark this transport cannot read at all,
        // "skipped" a phase that genuinely did not happen - no TLS on plain HTTP, no connection phases
        // on a reused connection.
        public string absent { get; set; }
    }

    sealed class WebRequestTimingsResponse
    {
        public double totalMs { get; set; }
        public List<WebRequestPhaseResponse> phases { get; set; }
    }

    class WebRequestBodyMetaResponse
    {
        public bool available { get; set; }

        // Null once available. Otherwise why there is nothing: transportCannotReport,
        // notCapturedForHttpClient, pendingCompletion, stoppedMidRequest, nothingSent, captureDisabled,
        // binary or empty.
        public string absent { get; set; }
        public string absentDescription { get; set; }

        public ulong totalLength { get; set; }
        public uint capturedLength { get; set; }
        public bool truncated { get; set; }
        public bool binary { get; set; }
        public string contentType { get; set; }
        public string charset { get; set; }
    }

    sealed class WebRequestBodiesResponse
    {
        public WebRequestBodyMetaResponse request { get; set; }
        public WebRequestBodyMetaResponse response { get; set; }
    }

    sealed class WebRequestDetailResponse : WebRequestRowResponse
    {
        // Null until the frame the request finished on is read, which reads differently from a request
        // that finished carrying none - that is an empty list.
        public WebRequestHeadersResponse headers { get; set; }

        // Null unless the transport measured the phases, which most cannot.
        public WebRequestTimingsResponse timings { get; set; }

        public WebRequestBodiesResponse bodies { get; set; }
    }

    sealed class WebRequestDetailListResponse
    {
        public List<WebRequestDetailResponse> requests { get; set; }

        // Ids asked for that the capture no longer holds, so one evicted request does not fail the rest.
        public List<ulong> missing { get; set; }
    }

    sealed class WebRequestBodyResponse : WebRequestBodyMetaResponse
    {
        public ulong requestId { get; set; }
        public string kind { get; set; }
        public string encoding { get; set; }

        // "frame" is the captured bytes read back exactly. "mergedCapture" is the decoded text the log
        // kept after the frame was evicted, which cannot be re-encoded byte for byte.
        public string readFrom { get; set; }

        // In bytes of the body before encoding, not of the base64 or hex that carries it. For
        // mergedCapture text, which has no bytes left, it is the UTF-8 size of the returned text.
        public int? returnedLength { get; set; }
        public bool returnedComplete { get; set; }

        public string body { get; set; }
    }

    sealed class WebRequestGroupCountResponse
    {
        public string name { get; set; }
        public int count { get; set; }
    }

    sealed class WebRequestDurationStatsResponse
    {
        // Finished requests only. An in-flight duration is elapsed-so-far, so counting it would pull
        // both percentiles down by an amount nothing in the output could show.
        public int samples { get; set; }
        public double? p50Ms { get; set; }
        public double? p95Ms { get; set; }
    }

    sealed class WebRequestByteTotalsResponse
    {
        public ulong downloaded { get; set; }
        public ulong uploaded { get; set; }

        // A floor rather than a total: a transport that cannot count bytes contributed nothing to it.
        public bool downloadedIsLowerBound { get; set; }
        public bool uploadedIsLowerBound { get; set; }
    }

    sealed class WebRequestEvictedResponse
    {
        public int count { get; set; }
        public int completed { get; set; }

        // Failed or answered with 4xx/5xx, as the Profiler window counts errors.
        public int errors { get; set; }
        public int inFlight { get; set; }
    }

    // total and bytes cover the whole capture. Everything else covers the retained requests only,
    // because an evicted one is kept as a count, not a record.
    sealed class WebRequestSummaryResponse
    {
        public int total { get; set; }
        public int retained { get; set; }
        public WebRequestEvictedResponse evicted { get; set; }
        public int inFlight { get; set; }
        public int completed { get; set; }
        public int failed { get; set; }
        public List<WebRequestGroupCountResponse> hosts { get; set; }
        public List<WebRequestGroupCountResponse> statuses { get; set; }
        public WebRequestDurationStatsResponse durations { get; set; }
        public WebRequestByteTotalsResponse bytes { get; set; }
        public List<WebRequestRowResponse> slowest { get; set; }
        public List<WebRequestRowResponse> failures { get; set; }
        public List<string> warnings { get; set; }
    }

    sealed class WebRequestErrorResponse
    {
        public string error { get; set; }
        public string hint { get; set; }
    }
}
