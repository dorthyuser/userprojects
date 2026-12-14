<?xml version="1.0" encoding="UTF-8"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform" xmlns:p="urn:example:pricing" exclude-result-prefixes="p">
  <xsl:output method="xml" indent="no"/>
  <xsl:template match="/p:PriceUpdate">
    <StorePrice xmlns="urn:example:stores">
      <Article><xsl:value-of select="p:Material"/></Article>
      <Price currency="{p:Currency}"><xsl:value-of select="format-number(p:Amount, '0.00')"/></Price>
      <ValidFrom><xsl:value-of select="p:ValidFrom"/></ValidFrom>
    </StorePrice>
  </xsl:template>
</xsl:stylesheet>
