<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
  <xsl:template match="/SalesOrderResponse">
    <o:OrderConfirmation xmlns:o="urn:example:sales"><o:SalesOrderNumber><xsl:value-of select="Number"/></o:SalesOrderNumber><o:Status><xsl:value-of select="Status"/></o:Status></o:OrderConfirmation>
  </xsl:template>
</xsl:stylesheet>
