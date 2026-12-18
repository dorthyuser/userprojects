# Connecting the systems to Azure — PO1_export_20261216

What the teams of the connected systems do once, before the cut-over. AI2Dev made this list from the PI/PO export:
every system that sent to PI/PO or that PI/PO called, with the interfaces it takes part in. Nothing here changes a
system by itself — each team makes its change, tests it, and switches over when the interface's wave comes (section 4).

## 1. The network: how Azure and the systems reach each other

Choose one per system (the setup script's values decide the Azure side):

- **Public, with a fixed IP** (fastest; no network team needed on the Azure side): the interfaces call out from one
  address, the NAT gateway's (the setup script prints it); each receiver allows that address in its firewall or SAP Web
  Dispatcher, over HTTPS with a certificate from a public CA (or its CA certificate given to the Azure team). The
  senders call API Management's public address with the subscription key.
- **Site-to-site VPN** to the client's network: a VPN gateway in the interfaces' VNet (Azure side: an hour to create,
  about US$140 a month) and the client's VPN device (their network team: Azure's VPN IP, a shared key, the address
  ranges of both sides, IKEv2). The interfaces then reach private addresses; the senders reach API Management over the
  same link when API Management is in the VNet (Developer or Premium tier).
- **ExpressRoute, or RISE with SAP**: a private circuit from a provider (weeks), or SAP's VNet peered with the
  interfaces' VNet (a request to SAP for RISE). The interfaces' side is the same as with a VPN.

## 2. Systems that send — they called PI/PO, now they call Azure

### BS_CRM

- **SI_CustomerLookup_Out** — Customer lookup from the CRM (HTTP, synchronous) → Logic App.
  New address (PI/PO's, with API Management's host): `https://<API Management>.azure-api.net/sap/xi/adapter_plain?namespace=urn%3Acorvane%3Asales&interface=SI_CustomerLookup_Out&service=BS_CRM&party=&agency=&scheme=&QOS=BE`
  and the subscription key: header `Ocp-Apim-Subscription-Key`, or the query's `&subscription-key=<key>` where no header can be added.

### BS_ERP

- **SI_PriceUpdate_Out** — Price updates from ERP to the stores, in order (HTTP, exactly once in order, queue PRICES) → Azure Function.
  New address (PI/PO's, with API Management's host): `https://<API Management>.azure-api.net/sap/xi/adapter_plain?namespace=urn%3Acorvane%3Apricing&interface=SI_PriceUpdate_Out&service=BS_ERP&party=&agency=&scheme=&QOS=EOIO&queueid=PRICES`
  and the subscription key: header `Ocp-Apim-Subscription-Key`, or the query's `&subscription-key=<key>` where no header can be added.

### BS_BILLING

- **SI_Invoice_Out** — Invoices from the billing files to ERP (File, exactly once): planned — not migrated yet, it stays on PI/PO for now.

## 3. Systems Azure calls — PI/PO called them

### BS_ERP (SAP)

- **SI_CustomerLookup_Out** — Customer lookup from the CRM: SOAP at `https://erp.corvane.internal/sap/bc/srt/customer_read`, user `PI_SERVICE`. Keep it (and the user's rights) as PI/PO used it; allow the calls from Azure (section 1).
- **SI_Invoice_Out** — Invoices from the billing files to ERP: IDoc — planned, still from PI/PO.

  In SAP: the services stay active (SICF, SOAMANAGER for SOAP services, /IWFND/MAINT_SERVICE for OData), the technical
  user keeps its roles, and the calls from Azure are let through — the SAP Web Dispatcher's or firewall's allow-list
  (the fixed IP, section 1) or the private network.

### BS_STORES

- **SI_PriceUpdate_Out** — Price updates from ERP to the stores, in order: SOAP at `https://stores.corvane.internal/ws/price`, user `PI_SERVICE`. Keep it (and the user's rights) as PI/PO used it; allow the calls from Azure (section 1).

## 4. Then: test, cut over, keep the way back

1. **Test against the QA systems first**: the interfaces' settings point at QA (github-secrets.env, the workflow run
   again); each team sends a test message (SAP: SM59's connection test, then one real message) and checks the result
   in its system; the Azure team follows it in Application Insights.
2. **Cut over in waves**: a few interfaces at a time — the sender switches its address to API Management, PI/PO's
   channel for that interface is stopped. Watch the wave a few days before the next.
3. **The way back**: the sender's old address (PI/PO) is kept until the wave is accepted — switching back is the same
   one change.
4. **Production**: the same steps with production values: its own resource group, its own prefix of secrets.
