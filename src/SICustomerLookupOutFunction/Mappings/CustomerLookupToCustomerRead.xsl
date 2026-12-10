<?xml version="1.0" encoding="UTF-8"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform" xmlns:c="urn:example:sales" exclude-result-prefixes="c">
  <xsl:output method="xml" indent="no"/>
  <xsl:template match="/c:CustomerLookup">
    <CustomerRead xmlns="urn:example:erp">
      <CustomerNumber><xsl:value-of select="format-number(c:CustomerId, '0000000000')"/></CustomerNumber>
      <SalesOrganisation><xsl:value-of select="c:SalesOrg"/></SalesOrganisation>
    </CustomerRead>
  </xsl:template>
</xsl:stylesheet>
