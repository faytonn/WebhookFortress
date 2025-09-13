using System;


[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = false)]
public class WebhookEndpointAttribute : Attribute
{

    public string? Source { get; set; }

    public bool? EnableSignatureVerification { get; set; }


    public string? SignatureHeaderName { get; set; }


    public string? IdHeaderName { get; set; }

    public WebhookEndpointAttribute(string? source = null)
    {
        Source = source;
    }
}