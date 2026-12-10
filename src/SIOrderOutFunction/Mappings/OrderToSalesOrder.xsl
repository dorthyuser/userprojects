<?xml version="1.0" encoding="UTF-8"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform" xmlns:o="urn:example:sales" exclude-result-prefixes="o">
  <xsl:output method="xml" indent="no"/>
  <xsl:param name="plant"/>
  <xsl:template match="/o:Order">
    <SalesOrder>
      <SoldTo><xsl:value-of select="o:CustomerId"/></SoldTo>
      <Plant><xsl:value-of select="$plant"/></Plant>
      <xsl:for-each select="o:Item"><Line><Material><xsl:value-of select="@sku"/></Material><Quantity><xsl:value-of select="@qty"/></Quantity></Line></xsl:for-each>
    </SalesOrder>
  </xsl:template>
</xsl:stylesheet>
