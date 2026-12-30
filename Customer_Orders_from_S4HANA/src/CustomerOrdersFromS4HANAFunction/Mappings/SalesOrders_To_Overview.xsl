<?xml version="1.0" encoding="UTF-8"?>
<!-- The sales orders of a customer (A_SalesOrder of API_SALES_ORDER_SRV) to the overview the web shop shows -->
<xsl:stylesheet version="2.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
  <xsl:output method="xml" encoding="UTF-8" omit-xml-declaration="yes" indent="no"/>

  <xsl:param name="customerNumber"/>

  <xsl:template match="/A_SalesOrder">
    <customerOrders>
      <customerNumber><xsl:value-of select="$customerNumber"/></customerNumber>
      <numberOfOrders><xsl:value-of select="count(A_SalesOrderType)"/></numberOfOrders>
      <xsl:apply-templates select="A_SalesOrderType">
        <xsl:sort select="number(SalesOrder)" order="descending"/>
      </xsl:apply-templates>
    </customerOrders>
  </xsl:template>

  <xsl:template match="A_SalesOrderType">
    <orders>
      <salesOrder><xsl:value-of select="SalesOrder"/></salesOrder>
      <orderNumber><xsl:value-of select="PurchaseOrderByCustomer"/></orderNumber>
      <orderDate><xsl:value-of select="substring(CreationDate, 1, 10)"/></orderDate>
      <netAmount><xsl:value-of select="format-number(number(TotalNetAmount), '0.00')"/></netAmount>
      <currency><xsl:value-of select="TransactionCurrency"/></currency>
      <status>
        <xsl:choose>
          <xsl:when test="TotalCreditCheckStatus = 'B'">CREDIT_BLOCK</xsl:when>
          <xsl:when test="string(DeliveryBlockReason) != ''">DELIVERY_BLOCK</xsl:when>
          <xsl:when test="OverallSDProcessStatus = 'C'">COMPLETED</xsl:when>
          <xsl:when test="OverallSDProcessStatus = 'B'">IN_PROCESS</xsl:when>
          <xsl:otherwise>OPEN</xsl:otherwise>
        </xsl:choose>
      </status>
      <xsl:for-each select="to_Item/A_SalesOrderItemType">
        <items>
          <sku><xsl:value-of select="Material"/></sku>
          <description><xsl:value-of select="SalesOrderItemText"/></description>
          <quantity><xsl:value-of select="format-number(number(RequestedQuantity), '0')"/></quantity>
          <netAmount><xsl:value-of select="format-number(number(NetAmount), '0.00')"/></netAmount>
        </items>
      </xsl:for-each>
    </orders>
  </xsl:template>
</xsl:stylesheet>
