---
title: "SSLCertificate object"
slug: com_object_sslcertificate
parent: com_objects
index: 0
is_book: false
---

### Description

The SSLCertificate object represents a single SSL certificate set up in hMailServer.

### Methods

<div class="api_method_name">CreateSelfSigned(string HostNames)</div>

<div class="api_description">Creates a self-signed certificate for one or more host names, separated by commas. Call Save afterwards.</div>

<div class="api_method_name">Delete()</div>

<div class="api_description">Deletes the object from the database.</div>

<div class="api_method_name">RequestFromLetsEncrypt(string HostNames, bool AcceptTermsOfService)</div>

<div class="api_description">Requests a certificate from Let's Encrypt. The server has to be reachable from Internet on port 80. The certificate is renewed automatically. Call Save afterwards.</div>

<div class="api_method_name">Save()</div>

<div class="api_description">Saves changes of the object in the database.</div>

### Properties

<div class="api_method_name">string CertificateFile</div>

<div class="api_description">The certificate file.<br></div>

<div class="api_method_name">string ExpiryDate</div>

<div class="api_description">The date when the certificate expires, on the format yyyy-mm-dd. Empty if the file can't be read. <i>(read-only)</i></div>

<div class="api_method_name">long ID</div>

<div class="api_description">The unique database identifier for the object.<br> <i>(read-only)</i></div>

<div class="api_method_name">bool IsRenewedAutomatically</div>

<div class="api_description">True if the certificate comes from Let's Encrypt. <i>(read-only)</i></div>

<div class="api_method_name">string Name</div>

<div class="api_description">The name of the object.<br></div>

<div class="api_method_name">string PrivateKeyFile</div>

<div class="api_description">The private key file.<br></div>
